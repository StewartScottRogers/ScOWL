using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.PostgreSql;

/// <summary>PostgreSQL, over its own network protocol. It needs no driver.</summary>
public sealed class PostgreSqlProvider : IDatabaseProvider
{
    /// <inheritdoc/>
    public string Name => "postgresql";

    /// <inheritdoc/>
    public string Description => "PostgreSQL 11 or later. The connection information is Host=...;Database=...;Username=...;Password=... or a postgresql:// address";

    /// <inheritdoc/>
    public DatabaseCapabilities Capabilities => DatabaseCapabilities.Read;

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation)
    {
        ArgumentNullException.ThrowIfNull(connectionInformation);
        return new PostgreSqlSession(PostgreSqlConnection.Open(ConnectionSettings.Parse(connectionInformation), isReadOnly: true));
    }
}
