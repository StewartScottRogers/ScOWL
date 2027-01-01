using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sqlite;

/// <summary>A SQLite file, through the SQLite library of the operating system. The connection information is the file's path.</summary>
public sealed class SqliteProvider : IDatabaseProvider
{
    /// <inheritdoc/>
    public string Name => "sqlite";

    /// <inheritdoc/>
    public string Description => "A SQLite file. The connection information is its path";

    /// <inheritdoc/>
    public DatabaseCapabilities Capabilities => DatabaseCapabilities.Read;

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation) => Open(connectionInformation, CancellationToken.None);

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connectionInformation);
        SqliteConnection connection = SqliteConnection.Open(connectionInformation, isReadOnly: true, cancellationToken);
        try
        {
            return new SqliteSession(connection);
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }
}
