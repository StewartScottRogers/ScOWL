using System.Text;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Odbc;

/// <summary>
/// A connection through the operating system's ODBC driver manager, called directly, with no package.
/// Use it from one thread at a time.
/// </summary>
public sealed class OdbcConnection : IDisposable
{
    private const int PoolingAttribute = 201;
    private const nint OnePoolPerDriver = 1;
    private const int OdbcVersionAttribute = 200;
    private const nint OdbcVersion3 = 3;
    private const int AccessModeAttribute = 101;
    private const nint ReadOnlyAccess = 1;
    private const int AutomaticCommitAttribute = 102;
    private const ushort NeverPrompt = 0;
    private const short NullTerminated = -3;

    // One for the whole process, and never freed: the pool of open connections lives as long as it does.
    // It holds nothing about any question, and ODBC lets any number of threads use it.
    private static readonly Lazy<nint> Environment = new(CreateEnvironment, LazyThreadSafetyMode.PublicationOnly);

    private nint _connection;
    private bool _isConnected;
    private bool _hasTransaction;
    private bool _hasLongRealNumbers;
    private CancellationToken _session;

    private OdbcConnection()
    {
    }

    /// <summary>Connects.</summary>
    /// <param name="connectionString">An ODBC connection string that names a driver.</param>
    /// <param name="isReadOnly">Whether to tell the driver that nothing will be written. Not every driver enforces it.</param>
    /// <returns>The open connection.</returns>
    /// <exception cref="DatabaseException">The connection failed.</exception>
    public static OdbcConnection Open(string connectionString, bool isReadOnly) => Open(connectionString, isReadOnly, hasLongRealNumbers: false);

    /// <summary>Connects.</summary>
    /// <param name="connectionString">An ODBC connection string that names a driver.</param>
    /// <param name="isReadOnly">Whether to tell the driver that nothing will be written. Not every driver enforces it.</param>
    /// <param name="hasLongRealNumbers">
    /// Whether real numbers with more digits than a double are decimals. Oracle's driver calls every calculated number real,
    /// and a double would cut most of them short.
    /// </param>
    /// <returns>The open connection.</returns>
    /// <exception cref="DatabaseException">The connection failed.</exception>
    public static OdbcConnection Open(string connectionString, bool isReadOnly, bool hasLongRealNumbers) =>
        Open(connectionString, isReadOnly, hasLongRealNumbers, CancellationToken.None);

    /// <summary>Connects, and lets a cancellation stop the connection's work.</summary>
    /// <param name="connectionString">An ODBC connection string that names a driver.</param>
    /// <param name="isReadOnly">Whether to tell the driver that nothing will be written. Not every driver enforces it.</param>
    /// <param name="hasLongRealNumbers">Whether real numbers with more digits than a double are decimals.</param>
    /// <param name="cancellationToken">
    /// Stops the wait for the connection, and every statement without a token of its own. A driver cannot be stopped
    /// while it connects, so it goes on by itself, and the connection that it may still make is closed.
    /// </param>
    /// <returns>The open connection.</returns>
    /// <exception cref="DatabaseException">The connection failed.</exception>
    /// <exception cref="OperationCanceledException">It was cancelled.</exception>
    public static OdbcConnection Open(string connectionString, bool isReadOnly, bool hasLongRealNumbers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connectionString);
        return Abandonment.Wait(() => OpenNow(connectionString, isReadOnly, hasLongRealNumbers, cancellationToken), cancellationToken);
    }

    private static OdbcConnection OpenNow(string connectionString, bool isReadOnly, bool hasLongRealNumbers, CancellationToken session)
    {
        OdbcConnection connection = new() { _hasLongRealNumbers = hasLongRealNumbers, _session = session };
        try
        {
            connection.Connect(connectionString, isReadOnly);
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>Lists the ODBC drivers of this computer.</summary>
    /// <returns>Their names.</returns>
    /// <exception cref="DatabaseException">This computer has no ODBC.</exception>
    public static IReadOnlyList<string> ReadDriverNames()
    {
        const ushort First = 2;
        const ushort Next = 1;

        // The environment remembers how far a list has come, so two threads must not read it at once.
        lock (Environment)
        {
            List<string> names = [];
            char[] name = new char[256];
            ushort direction = First;
            while (NativeOdbc.SQLDriversW(Environment.Value, direction, name, (short)name.Length, out short length, nint.Zero, 0, nint.Zero)
                is NativeOdbc.Success or NativeOdbc.SuccessWithInformation)
            {
                names.Add(new string(name, 0, Math.Min((int)length, name.Length - 1)));
                direction = Next;
            }

            return names;
        }
    }

    /// <summary>Starts a transaction, which ends without any change when the connection closes.</summary>
    public void StartTransaction()
    {
        ThrowIfFailed(NativeOdbc.SQLSetConnectAttrW(_connection, AutomaticCommitAttribute, 0, 0), NativeOdbc.ConnectionHandle, _connection);
        _hasTransaction = true;
    }

    /// <summary>Runs a statement and hands over its rows one at a time.</summary>
    /// <param name="sql">The statement, with a question mark for each value.</param>
    /// <param name="parameters">The values.</param>
    /// <param name="cancellationToken">Stops the statement, also while the database is still looking for the next row.</param>
    /// <returns>The rows.</returns>
    public IEnumerable<IReadOnlyList<object?>> Query(string sql, IReadOnlyList<object> parameters, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sql);
        ArgumentNullException.ThrowIfNull(parameters);
        CancellationToken stop = cancellationToken.CanBeCanceled ? cancellationToken : _session;
        return Interruption.Watch(ReadRows(sql, parameters, stop), stop);
    }

    /// <summary>Runs a statement that returns no rows.</summary>
    /// <param name="sql">The statement.</param>
    public void Execute(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        using OdbcStatement statement = OdbcStatement.Create(_connection);
        statement.Execute(sql, [], _hasLongRealNumbers);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_hasTransaction)
        {
            // A closed connection can be handed out again, and must then be as it was.
            const short Undo = 1;
            _ = NativeOdbc.SQLEndTran(NativeOdbc.ConnectionHandle, _connection, Undo);
            _ = NativeOdbc.SQLSetConnectAttrW(_connection, AutomaticCommitAttribute, 1, 0);
            _hasTransaction = false;
        }

        if (_isConnected)
        {
            _ = NativeOdbc.SQLDisconnect(_connection);
            _isConnected = false;
        }

        if (_connection != nint.Zero)
        {
            _ = NativeOdbc.SQLFreeHandle(NativeOdbc.ConnectionHandle, _connection);
            _connection = nint.Zero;
        }
    }

    internal static void ThrowIfFailed(short result, short handleType, nint handle)
    {
        if (result is NativeOdbc.Success or NativeOdbc.SuccessWithInformation or NativeOdbc.NoData)
        {
            return;
        }

        throw new DatabaseException(ReadMessages(handleType, handle));
    }

    private static string ReadMessages(short handleType, nint handle)
    {
        StringBuilder messages = new();
        char[] state = new char[6];
        char[] message = new char[1024];
        for (short record = 1; ; record++)
        {
            short result = NativeOdbc.SQLGetDiagRecW(handleType, handle, record, state, out _, message, (short)message.Length, out short length);
            if (result is not (NativeOdbc.Success or NativeOdbc.SuccessWithInformation))
            {
                break;
            }

            int shownLength = Math.Min((int)length, message.Length - 1);
            messages.Append(messages.Length > 0 ? " " : string.Empty).Append(new string(message, 0, shownLength).TrimEnd('\0', '\n'));
        }

        return messages.Length > 0 ? messages.ToString() : "The ODBC driver failed and gave no reason.";
    }

    private static nint CreateEnvironment()
    {
        try
        {
            // Opening a connection is slow, so the driver manager keeps closed ones for a while and hands them out again.
            // Where it cannot, such as in unixODBC without its setting for this, connections still work.
            _ = NativeOdbc.SQLSetEnvAttr(nint.Zero, PoolingAttribute, OnePoolPerDriver, 0);
            ThrowIfFailed(NativeOdbc.SQLAllocHandle(NativeOdbc.EnvironmentHandle, nint.Zero, out nint environment), NativeOdbc.EnvironmentHandle, environment);
            ThrowIfFailed(NativeOdbc.SQLSetEnvAttr(environment, OdbcVersionAttribute, OdbcVersion3, 0), NativeOdbc.EnvironmentHandle, environment);
            return environment;
        }
        catch (DllNotFoundException exception)
        {
            throw new DatabaseException("This computer has no ODBC driver manager. On Linux and macOS, install unixODBC.", exception);
        }
    }

    private void Connect(string connectionString, bool isReadOnly)
    {
        nint environment = Environment.Value;
        ThrowIfFailed(NativeOdbc.SQLAllocHandle(NativeOdbc.ConnectionHandle, environment, out _connection), NativeOdbc.EnvironmentHandle, environment);
        if (isReadOnly)
        {
            ThrowIfFailed(NativeOdbc.SQLSetConnectAttrW(_connection, AccessModeAttribute, ReadOnlyAccess, 0), NativeOdbc.ConnectionHandle, _connection);
        }

        short result = NativeOdbc.SQLDriverConnectW(_connection, nint.Zero, connectionString, NullTerminated, nint.Zero, 0, nint.Zero, NeverPrompt);
        ThrowIfFailed(result, NativeOdbc.ConnectionHandle, _connection);
        _isConnected = true;
    }

    private IEnumerable<IReadOnlyList<object?>> ReadRows(string sql, IReadOnlyList<object> parameters, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(!_isConnected, this);
        cancellationToken.ThrowIfCancellationRequested();
        using OdbcStatement statement = OdbcStatement.Create(_connection);
        using Interruption interruption = new(statement.Cancel, TimeSpan.FromMilliseconds(100), cancellationToken);
        statement.Execute(sql, parameters, _hasLongRealNumbers);
        while (statement.ReadRow() is object?[] row)
        {
            yield return row;
            cancellationToken.ThrowIfCancellationRequested();
        }
    }
}
