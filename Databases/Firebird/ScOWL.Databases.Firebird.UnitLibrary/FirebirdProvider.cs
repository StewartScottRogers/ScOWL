using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Network;

namespace ScOWL.Databases.Firebird;

/// <summary>Firebird, over its own network protocol. It needs no driver.</summary>
public sealed class FirebirdProvider : IDatabaseProvider
{
    private static readonly ServerKind Kind = new("Firebird", ["firebird"], UsualPort: 3050, UserIsDatabase: false);

    /// <inheritdoc/>
    public string Name => "firebird";

    /// <inheritdoc/>
    public string Description => "Firebird 4 or later. The connection information is Host=...;Database=...;Username=...;Password=... with the path or the alias of the database on the server";

    /// <inheritdoc/>
    public DatabaseCapabilities Capabilities => DatabaseCapabilities.Read;

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation) => Open(connectionInformation, CancellationToken.None);

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connectionInformation);
        return new FirebirdSession(FirebirdConnection.Open(ReadSettings(connectionInformation), isReadOnly: true, session: cancellationToken));
    }

    internal static ConnectionSettings ReadSettings(string connectionInformation) => ConnectionSettings.Parse(connectionInformation, Kind);
}
