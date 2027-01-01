using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Network;
using ScOWL.Databases.Odbc;

namespace ScOWL.Databases.Oracle;

/// <summary>Oracle Database, through Oracle's own ODBC driver.</summary>
public sealed class OracleProvider : IDatabaseProvider
{
    private static readonly ServerKind Kind = new("Oracle", ["oracle"], UsualPort: 1521, UserIsDatabase: false);

    // The language of the texts and numbers that the session writes and reads does not depend on the computer's.
    private const string Setup = """
        ALTER SESSION SET NLS_NUMERIC_CHARACTERS = '.,' NLS_COMP = BINARY NLS_SORT = BINARY NLS_DATE_FORMAT = 'YYYY-MM-DD'
            NLS_TIMESTAMP_FORMAT = 'YYYY-MM-DD"T"HH24:MI:SS.FF' TIME_ZONE = 'UTC'
        """;

    /// <inheritdoc/>
    public string Name => "oracle";

    /// <inheritdoc/>
    public string Description => "Oracle Database 23ai or later. The connection information is Host=...;Database=...;Username=...;Password=... with the name of the service, or an ODBC connection string with DBQ=. Needs Oracle's ODBC driver";

    /// <inheritdoc/>
    public DatabaseCapabilities Capabilities => DatabaseCapabilities.Read;

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation) => Open(connectionInformation, CancellationToken.None);

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connectionInformation);
        return new OracleSession(Connect(connectionInformation, isReadOnly: true, cancellationToken));
    }

    // Neither the driver's connect nor the statements that set up the session can be stopped, so the wait for them is.
    internal static OdbcConnection Connect(string connectionInformation, bool isReadOnly, CancellationToken cancellationToken = default) =>
        Abandonment.Wait(() => ConnectNow(connectionInformation, isReadOnly, cancellationToken), cancellationToken);

    private static OdbcConnection ConnectNow(string connectionInformation, bool isReadOnly, CancellationToken session)
    {
        DriverLanguage.Prepare();

        // Told that nothing will be written, Oracle's driver starts a transaction of its own, and the one below is then refused.
        string connectionString = CompleteConnectionString(connectionInformation, OdbcConnection.ReadDriverNames);
        OdbcConnection connection = OdbcConnection.Open(connectionString, isReadOnly: false, hasLongRealNumbers: true, session);
        try
        {
            connection.Execute(Setup);
            if (isReadOnly)
            {
                connection.StartTransaction();
                connection.Execute("SET TRANSACTION READ ONLY");
            }

            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    internal static string CompleteConnectionString(string connectionInformation, Func<IReadOnlyList<string>> readDriverNames)
    {
        string[] names = [.. connectionInformation.Split(';').Select(part => part.Split('=')[0].Trim().ToUpperInvariant())];
        string address = names.Intersect(["DBQ", "DSN"]).Any() ? connectionInformation : WriteAddress(ConnectionSettings.Parse(connectionInformation, Kind));
        if (names.Intersect(["DRIVER", "DSN"]).Any())
        {
            return address;
        }

        // Each version has a name of its own, such as "Oracle in instantclient_23_26".
        string? driver = readDriverNames().Where(name => name.StartsWith("Oracle", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal).LastOrDefault();
        return driver is null
            ? throw new DatabaseException("No ODBC driver for Oracle was found. Install the Basic Light and ODBC packages of Oracle's Instant Client.")
            : $"Driver={{{driver}}};{address}";
    }

    private static string WriteAddress(ConnectionSettings settings)
    {
        if (settings.Encryption is not (Encryption.Prefer or Encryption.Disable))
        {
            throw new DatabaseException("For Oracle, SslMode cannot ask for encryption. Write DBQ=tcps://myserver:2484/myservice;UID=me;PWD=secret instead.");
        }

        // Oracle's driver has no way to write these.
        if ($"{settings.User}{settings.Password}{settings.Database}".Contains(';', StringComparison.Ordinal))
        {
            throw new DatabaseException("Oracle's ODBC driver does not take a semicolon in a name or a password.");
        }

        return $"DBQ=//{settings.Host}:{settings.Port}/{settings.Database};UID={settings.User};PWD={settings.Password}";
    }
}
