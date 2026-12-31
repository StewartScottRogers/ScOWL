using System.Data.Common;
using System.IO.Compression;
using System.Text;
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
    protected override async Task LoadExportAsync(DbConnection connection, Dataset dataset, ZipArchive rows)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        foreach (string schema in dataset.Tables.Where(table => table.Name.Contains('.', StringComparison.Ordinal)).Select(table => table.Name.Split('.')[0]).Distinct())
        {
            await RunAsync(connection, $"CREATE SCHEMA IF NOT EXISTS {QuoteColumn(schema)}").ConfigureAwait(false);
        }

        // DuckDB reads a CSV far faster than it takes rows one by one, so each table goes through a file.
        string csv = Path.Combine(Path.GetTempPath(), $"scowl-nest-{Guid.NewGuid():N}.csv");
        try
        {
            foreach (DatasetTable table in dataset.Tables)
            {
                await RunAsync(connection, Dialect.WriteCreate(table)).ConfigureAwait(false);
                long count = 0;
                await using (StreamWriter writer = new(csv, false, new UTF8Encoding(false)))
                {
                    foreach (IReadOnlyList<string?> row in ExportRows.Read(rows, table))
                    {
                        RowFiles.Write(writer, row);
                        count++;
                    }
                }

                if (count > 0)
                {
                    await RunAsync(connection, $"COPY {QuoteTable(table.Name)} FROM '{csv.Replace("'", "''", StringComparison.Ordinal)}' (FORMAT csv, AUTO_DETECT false, HEADER false, NEW_LINE '\\n', DELIMITER ',', QUOTE '\"', ESCAPE '\"', NULLSTR '', allow_quoted_nulls false, max_line_size 8000000)").ConfigureAwait(false);
                }
            }
        }
        finally
        {
            File.Delete(csv);
        }
    }

    /// <inheritdoc/>
    public override CatalogQueries Catalog { get; } = new(
        """
        SELECT CASE WHEN table_schema = 'main' THEN '' ELSE table_schema END, table_name, column_name, data_type, CASE WHEN is_nullable = 'YES' THEN 1 ELSE 0 END
        FROM information_schema.columns ORDER BY table_schema, table_name, ordinal_position
        """,
        """
        SELECT schema, table_name, column_name FROM (
            SELECT CASE WHEN schema_name = 'main' THEN '' ELSE schema_name END AS schema, table_name,
                unnest(constraint_column_names) AS column_name, generate_subscripts(constraint_column_names, 1) AS place
            FROM duckdb_constraints() WHERE constraint_type = 'PRIMARY KEY')
        ORDER BY schema, table_name, place
        """,
        """
        SELECT schema, table_name, constraint_index, column_name, schema, referenced_table, referenced_name FROM (
            SELECT CASE WHEN schema_name = 'main' THEN '' ELSE schema_name END AS schema, table_name, constraint_index, referenced_table,
                unnest(constraint_column_names) AS column_name, unnest(referenced_column_names) AS referenced_name,
                generate_subscripts(constraint_column_names, 1) AS place
            FROM duckdb_constraints() WHERE constraint_type = 'FOREIGN KEY')
        ORDER BY schema, table_name, constraint_index, place
        """);

    /// <inheritdoc/>
    public override string CatalogType(string type) => CatalogTypes.Fill(new Dictionary<string, string> { ["int"] = "INTEGER", ["bigint"] = "BIGINT", ["bool"] = "BOOLEAN", ["date"] = "DATE", ["datetime"] = "TIMESTAMP", ["text"] = "VARCHAR", ["decimal"] = "DECIMAL{0}", ["moment"] = "TIMESTAMP" }, type);
}
