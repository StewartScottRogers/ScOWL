using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.DuckDb;

/// <summary>An open DuckDB file. Use it from one thread at a time.</summary>
internal sealed class DuckDbConnection : IDisposable
{
    private nint _database;
    private nint _connection;
    private CancellationToken _session;

    private DuckDbConnection(nint database, nint connection)
    {
        _database = database;
        _connection = connection;
    }

    /// <summary>Opens a file. A cancellation of the session stops every statement without a token of its own.</summary>
    internal static DuckDbConnection Open(string path, bool isReadOnly, CancellationToken session = default)
    {
        session.ThrowIfCancellationRequested();
        try
        {
            nint database = OpenDatabase(path, isReadOnly);
            if (NativeDuckDb.duckdb_connect(database, out nint connection) != NativeDuckDb.Ok)
            {
                NativeDuckDb.duckdb_close(ref database);
                throw new DatabaseException("DuckDB opened the file, but does not answer.");
            }

            return new DuckDbConnection(database, connection) { _session = session };
        }
        catch (DllNotFoundException exception)
        {
            throw new DatabaseException($"This computer has no DuckDB library. Get it from https://duckdb.org/install and put {exception.Message} beside this program.", exception);
        }
    }

    /// <summary>Runs a statement and hands over its rows one at a time.</summary>
    internal IEnumerable<object?[]> Query(string sql, IReadOnlyList<object> parameters, CancellationToken cancellationToken)
    {
        CancellationToken stop = cancellationToken.CanBeCanceled ? cancellationToken : _session;
        return Interruption.Watch(ReadRows(sql, parameters, stop), stop);
    }

    private IEnumerable<object?[]> ReadRows(string sql, IReadOnlyList<object> parameters, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_connection == nint.Zero, this);
        cancellationToken.ThrowIfCancellationRequested();
        nint statement = PrepareReadable(sql);
        using Interruption interruption = new(() => NativeDuckDb.duckdb_interrupt(_connection), TimeSpan.FromMilliseconds(100), cancellationToken);
        NativeDuckDb.Answer answer = default;
        try
        {
            for (int index = 0; index < parameters.Count; index++)
            {
                Bind(statement, (ulong)index + 1, parameters[index]);
            }

            if (NativeDuckDb.duckdb_execute_prepared_streaming(statement, out answer) != NativeDuckDb.Ok)
            {
                throw CreateError(NativeDuckDb.duckdb_result_error(ref answer));
            }

            ColumnReader[] readers = [.. Enumerable.Range(0, (int)NativeDuckDb.duckdb_column_count(ref answer)).Select(column => CreateReader(ref answer, column))];
            while (FetchRows(ref answer, readers) is object?[][] rows)
            {
                foreach (object?[] row in rows)
                {
                    yield return row;
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }
        }
        finally
        {
            NativeDuckDb.duckdb_destroy_result(ref answer);
            NativeDuckDb.duckdb_destroy_prepare(ref statement);
        }
    }

    public void Dispose()
    {
        NativeDuckDb.duckdb_disconnect(ref _connection);
        NativeDuckDb.duckdb_close(ref _database);
    }

    // DuckDB reads a file when a table has its name, such as "secret.csv". Without access to anything outside, it does not.
    private static nint OpenDatabase(string path, bool isReadOnly)
    {
        (string Name, string Value)[] settings =
        [
            ("access_mode", isReadOnly ? "READ_ONLY" : "AUTOMATIC"),
            ("enable_external_access", "false"),
            ("autoinstall_known_extensions", "false"),
            ("autoload_known_extensions", "false"),
        ];
        _ = NativeDuckDb.duckdb_create_config(out nint config);
        try
        {
            foreach ((string name, string value) in settings)
            {
                if (NativeDuckDb.duckdb_set_config(config, name, value) != NativeDuckDb.Ok)
                {
                    throw new DatabaseException($"This DuckDB library does not know the setting {name}, which ScOWL needs.");
                }
            }

            if (NativeDuckDb.duckdb_open_ext(path, out nint database, config, out nint error) == NativeDuckDb.Ok)
            {
                return database;
            }

            DatabaseException exception = CreateError(error);
            NativeDuckDb.duckdb_free(error);
            throw exception;
        }
        finally
        {
            NativeDuckDb.duckdb_destroy_config(ref config);
        }
    }

    // DuckDB has many types that ScOWL does not read, such as lists. It can write each of them as a text.
    private nint PrepareReadable(string sql)
    {
        nint statement = Prepare(sql);
        ValueKind[] kinds = [.. Enumerable.Range(0, (int)NativeDuckDb.duckdb_prepared_statement_column_count(statement))
            .Select(column => (ValueKind)NativeDuckDb.duckdb_prepared_statement_column_type(statement, (ulong)column))];
        string?[] types = [.. kinds.Select(FindReadableType)];
        if (types.All(type => type is null))
        {
            return statement;
        }

        NativeDuckDb.duckdb_destroy_prepare(ref statement);
        IEnumerable<string> columns = types.Select((type, number) => type is null ? $"w.c{number}" : $"CAST(w.c{number} AS {type})");
        IEnumerable<string> names = types.Select((_, number) => $"c{number.ToString(CultureInfo.InvariantCulture)}");
        return Prepare($"SELECT {string.Join(", ", columns)}\nFROM (\n{sql}\n) AS w({string.Join(", ", names)})");
    }

    private static string? FindReadableType(ValueKind kind) => kind switch
    {
        ValueKind.MomentInSeconds or ValueKind.MomentInMilliseconds or ValueKind.MomentInNanoseconds => "TIMESTAMP",
        _ => Enum.IsDefined(kind) ? null : "VARCHAR",
    };

    private nint Prepare(string sql)
    {
        if (NativeDuckDb.duckdb_prepare(_connection, sql, out nint statement) == NativeDuckDb.Ok)
        {
            return statement;
        }

        DatabaseException exception = CreateError(NativeDuckDb.duckdb_prepare_error(statement));
        NativeDuckDb.duckdb_destroy_prepare(ref statement);
        throw exception;
    }

    private static void Bind(nint statement, ulong number, object value)
    {
        int result = value switch
        {
            long whole => NativeDuckDb.duckdb_bind_int64(statement, number, whole),
            double real => NativeDuckDb.duckdb_bind_double(statement, number, real),
            bool truth => NativeDuckDb.duckdb_bind_boolean(statement, number, truth ? (byte)1 : (byte)0),

            // The SQL says how many digits to make of it.
            decimal exact => BindText(statement, number, exact.ToString(CultureInfo.InvariantCulture)),
            string text => BindText(statement, number, text),
            _ => throw new NotSupportedException($"A value of type {value.GetType().Name} cannot be sent to a database."),
        };
        if (result != NativeDuckDb.Ok)
        {
            throw new DatabaseException("DuckDB does not take a value of the question.");
        }
    }

    // An empty array becomes a null pointer, so an empty text sends one unused byte.
    private static int BindText(nint statement, ulong number, string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        return NativeDuckDb.duckdb_bind_varchar_length(statement, number, bytes.Length == 0 ? [0] : bytes, (ulong)bytes.Length);
    }

    private static ColumnReader CreateReader(ref NativeDuckDb.Answer answer, int column)
    {
        nint type = NativeDuckDb.duckdb_column_logical_type(ref answer, (ulong)column);
        try
        {
            ValueKind kind = (ValueKind)NativeDuckDb.duckdb_get_type_id(type);
            return kind == ValueKind.Exact
                ? new ColumnReader(kind, (ValueKind)NativeDuckDb.duckdb_decimal_internal_type(type), NativeDuckDb.duckdb_decimal_scale(type))
                : new ColumnReader(kind, kind, 0);
        }
        finally
        {
            NativeDuckDb.duckdb_destroy_logical_type(ref type);
        }
    }

    // DuckDB hands over some thousands of values of each column at once. After the last ones, or a failure, there is nothing.
    private static object?[][]? FetchRows(ref NativeDuckDb.Answer answer, ColumnReader[] readers)
    {
        nint chunk = NativeDuckDb.duckdb_fetch_chunk(answer);
        if (chunk == nint.Zero)
        {
            nint error = NativeDuckDb.duckdb_result_error(ref answer);
            return error == nint.Zero ? null : throw CreateError(error);
        }

        try
        {
            object?[][] rows = new object?[(int)NativeDuckDb.duckdb_data_chunk_get_size(chunk)][];
            for (int row = 0; row < rows.Length; row++)
            {
                rows[row] = new object?[readers.Length];
            }

            for (int column = 0; column < readers.Length; column++)
            {
                nint vector = NativeDuckDb.duckdb_data_chunk_get_vector(chunk, (ulong)column);
                nint data = NativeDuckDb.duckdb_vector_get_data(vector);
                nint present = NativeDuckDb.duckdb_vector_get_validity(vector);
                for (int row = 0; row < rows.Length; row++)
                {
                    rows[row][column] = IsPresent(present, row) ? readers[column].Read(data, row) : null;
                }
            }

            return rows;
        }
        finally
        {
            NativeDuckDb.duckdb_destroy_data_chunk(ref chunk);
        }
    }

    // One bit for each row. Without any bits, every value is present.
    private static bool IsPresent(nint bits, int row)
    {
        const int BitsInAByte = 8;
        return bits == nint.Zero || (Marshal.ReadByte(bits, row / BitsInAByte) & (1 << (row % BitsInAByte))) != 0;
    }

    private static DatabaseException CreateError(nint text) => new(Marshal.PtrToStringUTF8(text) ?? "DuckDB failed and gave no reason.");
}
