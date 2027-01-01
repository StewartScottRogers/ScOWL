using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.DuckDb;

/// <summary>A DuckDB file, through DuckDB's own library. The connection information is the file's path.</summary>
public sealed class DuckDbProvider : IDatabaseProvider
{
    /// <inheritdoc/>
    public string Name => "duckdb";

    /// <inheritdoc/>
    public string Description => "A DuckDB file. The connection information is its path. It needs DuckDB's library, from https://duckdb.org/install";

    /// <inheritdoc/>
    public DatabaseCapabilities Capabilities => DatabaseCapabilities.Read;

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation) => Open(connectionInformation, CancellationToken.None);

    /// <inheritdoc/>
    public IDatabaseSession Open(string connectionInformation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connectionInformation);
        return new DuckDbSession(DuckDbConnection.Open(connectionInformation, isReadOnly: true, cancellationToken));
    }
}
