using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Network;

namespace ScOWL.Databases.MySql;

/// <summary>MariaDB, over the network protocol that it shares with MySQL. It needs no driver.</summary>
public sealed class MariaDbProvider : IDatabaseProvider
{
    private static readonly ServerKind Kind = new("MariaDB", ["mariadb", "mysql"], UsualPort: 3306, UserIsDatabase: false);

    /// <inheritdoc/>
    public string Name => "mariadb";

    /// <inheritdoc/>
    public string Description => "MariaDB 10.6 or later. The connection information is Host=...;Database=...;Username=...;Password=... or a mariadb:// address";

    /// <inheritdoc/>
    public DatabaseCapabilities Capabilities => DatabaseCapabilities.Read;

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation) => Open(connectionInformation, CancellationToken.None);

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connectionInformation);
        ConnectionSettings settings = ConnectionSettings.Parse(connectionInformation, Kind);
        return new MySqlSession(MySqlConnection.Open(settings, isMariaDb: true, isReadOnly: true, cancellationToken), settings.Database, types => new MariaDbDialect(types));
    }
}
