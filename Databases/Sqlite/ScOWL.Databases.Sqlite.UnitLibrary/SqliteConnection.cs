using System.Runtime.InteropServices;
using System.Text;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sqlite;

/// <summary>An open SQLite file. Use it from one thread at a time.</summary>
internal sealed class SqliteConnection : IDisposable
{
    private const int MillisecondsToWaitForOthers = 5_000;
    private const string TooLarge = "The question is too large for SQLite. Ask a smaller one, with fewer conditions, values or statements.";

    // How SQLite's messages begin when a statement is over one of its limits. Their result codes do not tell.
    private static readonly string[] s_overLimit =
    [
        "Expression tree is too large",
        "parser stack overflow",
        "statement too long",
        "string or blob too big",
        "too many FROM clause terms",
        "at most 64 tables in a join",
        "too many terms in ",
        "too many columns in ",
        "too many SQL variables",
    ];

    private nint _database;

    private CancellationToken _session;

    private SqliteConnection(nint database) => _database = database;

    /// <summary>Opens a file. A cancellation of the session stops every statement without a token of its own.</summary>
    internal static SqliteConnection Open(string path, bool isReadOnly, CancellationToken session = default)
    {
        session.ThrowIfCancellationRequested();
        int flags = isReadOnly ? NativeSqlite.OpenReadOnly : NativeSqlite.OpenReadWrite | NativeSqlite.OpenCreate;
        try
        {
            int result = NativeSqlite.sqlite3_open_v2(path, out nint database, flags, nint.Zero);
            SqliteConnection connection = new(database) { _session = session };
            if (result != NativeSqlite.Ok)
            {
                using (connection)
                {
                    throw connection.CreateError();
                }
            }

            LetterCaseFunctions.AddTo(database);
            RoundingFunction.AddTo(database);
            NumberFunction.AddTo(database);
            TextNumberFunctions.AddTo(database);
            _ = NativeSqlite.sqlite3_busy_timeout(database, MillisecondsToWaitForOthers);
            return connection;
        }
        catch (DllNotFoundException exception)
        {
            throw new DatabaseException("This computer has no SQLite library. On Linux, install libsqlite3.", exception);
        }
    }

    /// <summary>Runs a statement and hands over its rows one at a time, as SQLite stores them.</summary>
    internal IEnumerable<object?[]> Query(string sql, IReadOnlyList<object> parameters, CancellationToken cancellationToken)
    {
        CancellationToken stop = cancellationToken.CanBeCanceled ? cancellationToken : _session;
        return Interruption.Watch(ReadRows(sql, parameters, stop), stop);
    }

    private IEnumerable<object?[]> ReadRows(string sql, IReadOnlyList<object> parameters, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_database == nint.Zero, this);
        cancellationToken.ThrowIfCancellationRequested();
        nint statement = Prepare(sql);
        using Interruption interruption = new(() => NativeSqlite.sqlite3_interrupt(_database), TimeSpan.FromMilliseconds(100), cancellationToken);
        try
        {
            for (int index = 0; index < parameters.Count; index++)
            {
                Bind(statement, index + 1, parameters[index]);
            }

            int columnCount = NativeSqlite.sqlite3_column_count(statement);
            while (Step(statement))
            {
                object?[] row = new object?[columnCount];
                for (int column = 0; column < columnCount; column++)
                {
                    row[column] = ReadValue(statement, column);
                }

                yield return row;
                cancellationToken.ThrowIfCancellationRequested();
            }
        }
        finally
        {
            _ = NativeSqlite.sqlite3_finalize(statement);
        }
    }

    /// <summary>Refuses a statement that is over one of SQLite's limits. It runs nothing, and leaves every other problem to the run.</summary>
    internal void RefuseTooLarge(string sql)
    {
        ObjectDisposedException.ThrowIf(_database == nint.Zero, this);
        int result = TryPrepare(sql, out nint statement);
        DatabaseException? error = result == NativeSqlite.Ok ? null : CreatePrepareError();
        _ = NativeSqlite.sqlite3_finalize(statement);
        if (error?.Message == TooLarge)
        {
            throw error;
        }
    }

    public void Dispose()
    {
        _ = NativeSqlite.sqlite3_close_v2(_database);
        _database = nint.Zero;
    }

    private static object? ReadValue(nint statement, int column) => NativeSqlite.sqlite3_column_type(statement, column) switch
    {
        NativeSqlite.IntegerValue => NativeSqlite.sqlite3_column_int64(statement, column),
        NativeSqlite.RealValue => NativeSqlite.sqlite3_column_double(statement, column),
        NativeSqlite.TextValue => Encoding.UTF8.GetString(ReadBytes(statement, column, NativeSqlite.sqlite3_column_text(statement, column))),
        NativeSqlite.BlobValue => ReadBytes(statement, column, NativeSqlite.sqlite3_column_blob(statement, column)),
        _ => null,
    };

    private static byte[] ReadBytes(nint statement, int column, nint start)
    {
        byte[] bytes = new byte[NativeSqlite.sqlite3_column_bytes(statement, column)];
        if (bytes.Length > 0)
        {
            Marshal.Copy(start, bytes, 0, bytes.Length);
        }

        return bytes;
    }

    private nint Prepare(string sql) =>
        TryPrepare(sql, out nint statement) == NativeSqlite.Ok ? statement : throw CreatePrepareError();

    private int TryPrepare(string sql, out nint statement)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(sql);
        return NativeSqlite.sqlite3_prepare_v2(_database, bytes, bytes.Length, out statement, nint.Zero);
    }

    // SQLite's own words for its limits speak of the SQL, which whoever asked has not seen.
    private DatabaseException CreatePrepareError()
    {
        DatabaseException error = CreateError();
        return s_overLimit.Any(start => error.Message.StartsWith(start, StringComparison.Ordinal))
            ? new DatabaseException(TooLarge, error)
            : error;
    }

    private void Bind(nint statement, int number, object value)
    {
        int result = value switch
        {
            long whole => NativeSqlite.sqlite3_bind_int64(statement, number, whole),
            double real => NativeSqlite.sqlite3_bind_double(statement, number, real),
            bool truth => NativeSqlite.sqlite3_bind_int64(statement, number, truth ? 1 : 0),

            // SQLite has no exact decimals: it stores them as the nearest real number, so that is what finds them.
            decimal exact => NativeSqlite.sqlite3_bind_double(statement, number, (double)exact),
            string text => BindText(statement, number, Encoding.UTF8.GetBytes(text)),
            _ => throw new NotSupportedException($"A value of type {value.GetType().Name} cannot be sent to a database."),
        };
        if (result != NativeSqlite.Ok)
        {
            throw CreateError();
        }
    }

    // SQLite takes a null pointer for NULL, which is what an empty array becomes, so an empty text sends one unused byte.
    private static int BindText(nint statement, int number, byte[] bytes) =>
        NativeSqlite.sqlite3_bind_text(statement, number, bytes.Length == 0 ? [0] : bytes, bytes.Length, NativeSqlite.CopyIt);

    private bool Step(nint statement) => NativeSqlite.sqlite3_step(statement) switch
    {
        NativeSqlite.Row => true,
        NativeSqlite.Done => false,
        _ => throw CreateError(),
    };

    private DatabaseException CreateError() =>
        new(Marshal.PtrToStringUTF8(NativeSqlite.sqlite3_errmsg(_database)) ?? "SQLite failed and gave no reason.");
}
