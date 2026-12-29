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

    /// <inheritdoc/>
    public override CatalogQueries Catalog { get; } = new(
        """
        SELECT '', table_name, column_name, data_type, CASE WHEN is_nullable = 'YES' THEN 1 ELSE 0 END
        FROM information_schema.columns ORDER BY table_name, ordinal_position
        """,
        """
        SELECT '', table_name, unnest(constraint_column_names) FROM duckdb_constraints()
        WHERE constraint_type = 'PRIMARY KEY' ORDER BY table_name
        """,
        """
        SELECT '', table_name, constraint_index, unnest(constraint_column_names), '', referenced_table, unnest(referenced_column_names)
        FROM duckdb_constraints() WHERE constraint_type = 'FOREIGN KEY' ORDER BY table_name, constraint_index
        """);

    /// <inheritdoc/>
    public override string CatalogType(string type) => CatalogTypes.Fill(new Dictionary<string, string> { ["int"] = "INTEGER", ["bool"] = "BOOLEAN", ["date"] = "DATE", ["datetime"] = "TIMESTAMP", ["text"] = "VARCHAR", ["decimal"] = "DECIMAL{0}" }, type);
}
