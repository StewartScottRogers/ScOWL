using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Network;

namespace ScOWL.Databases.PostgreSql;

/// <summary>PostgreSQL, over its own network protocol. It needs no driver.</summary>
public sealed class PostgreSqlProvider : IDatabaseProvider
{
    private static readonly ServerKind Kind = new("PostgreSQL", ["postgresql", "postgres"], UsualPort: 5432, UserIsDatabase: true);

    /// <inheritdoc/>
    public string Name => "postgresql";

    /// <inheritdoc/>
    public string Description => "PostgreSQL 11 or later. The connection information is Host=...;Database=...;Username=...;Password=... or a postgresql:// address";

    /// <inheritdoc/>
    public DatabaseCapabilities Capabilities => DatabaseCapabilities.Read;

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation) => Open(connectionInformation, CancellationToken.None);

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connectionInformation);
        return new PostgreSqlSession(PostgreSqlConnection.Open(ReadSettings(connectionInformation), isReadOnly: true, cancellationToken));
    }

    internal static ConnectionSettings ReadSettings(string connectionInformation) => ConnectionSettings.Parse(connectionInformation, Kind);
}
