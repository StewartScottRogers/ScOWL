using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Network;

namespace ScOWL.Databases.MySql;

/// <summary>MySQL, over its own network protocol. It needs no driver.</summary>
public sealed class MySqlProvider : IDatabaseProvider
{
    private static readonly ServerKind Kind = new("MySQL", ["mysql"], UsualPort: 3306, UserIsDatabase: false);

    /// <inheritdoc/>
    public string Name => "mysql";

    /// <inheritdoc/>
    public string Description => "MySQL 8.0.22 or later. The connection information is Host=...;Database=...;Username=...;Password=... or a mysql:// address";

    /// <inheritdoc/>
    public DatabaseCapabilities Capabilities => DatabaseCapabilities.Read;

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation) => Open(connectionInformation, CancellationToken.None);

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connectionInformation);
        ConnectionSettings settings = ReadSettings(connectionInformation);
        return new MySqlSession(MySqlConnection.Open(settings, isMariaDb: false, isReadOnly: true, cancellationToken), settings.Database, types => new MySqlDialect(types));
    }

    internal static ConnectionSettings ReadSettings(string connectionInformation) => ConnectionSettings.Parse(connectionInformation, Kind);
}
