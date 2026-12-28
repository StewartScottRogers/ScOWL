using System.Data.Common;
using DuckDB.NET.Data;

namespace ScOWL.Nest;

/// <summary>DuckDB.</summary>
/// <param name="storage">Where the files are.</param>
public sealed class DuckDbEngine(NestStorage storage) : FileEngine(storage)
{
    /// <inheritdoc/>
    public override string Name => "duckdb";

    /// <inheritdoc/>
    protected override SqlDialect Dialect => SqlDialect.DuckDb;

    /// <inheritdoc/>
    protected override string ReadOnly => "ACCESS_MODE=READ_ONLY";

    /// <inheritdoc/>
    protected override DbConnection Connect(string connectionString) => new DuckDBConnection(connectionString);
}
