using System.Data.Common;
using System.Globalization;
using System.IO.Compression;
using Microsoft.Data.Sqlite;

namespace ScOWL.Nest;

/// <summary>SQLite.</summary>
/// <param name="storage">Where the files are.</param>
public sealed class SqliteEngine(NestStorage storage) : FileEngine(storage)
{
    /// <inheritdoc/>
    public override string Name => "sqlite";

    /// <inheritdoc/>
    protected override SqlDialect Dialect => SqlDialect.Sqlite;

    /// <inheritdoc/>
    protected override string ReadOnly => "Mode=ReadOnly";

    /// <inheritdoc/>
    protected override string Unpooled => ";Pooling=False";

    /// <inheritdoc/>
    protected override DbConnection Connect(string connectionString) => new SqliteConnection(connectionString);

    /// <inheritdoc/>
    protected override async Task LoadExportAsync(DbConnection connection, Dataset dataset, ZipArchive rows)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(dataset);

        // The source has checked its links, and a row may come before the one it links to.
        await RunAsync(connection, "PRAGMA foreign_keys = OFF").ConfigureAwait(false);
        await using DbTransaction all = await connection.BeginTransactionAsync().ConfigureAwait(false);
        foreach (DatasetTable table in dataset.Tables)
        {
            await RunAsync(connection, Dialect.WriteCreate(table)).ConfigureAwait(false);
            await using DbCommand insert = connection.CreateCommand();
            insert.Transaction = all;
            insert.CommandText = $"INSERT INTO {QuoteTable(table.Name)} VALUES ({string.Join(", ", table.Columns.Select((_, number) => $"$p{number}"))})";
            DbParameter[] values =
            [
                .. table.Columns.Select((_, number) =>
                {
                    DbParameter value = insert.CreateParameter();
                    value.ParameterName = $"$p{number}";
                    insert.Parameters.Add(value);
                    return value;
                }),
            ];
            foreach (IReadOnlyList<string?> row in ExportRows.Read(rows, table))
            {
                for (int number = 0; number < values.Length; number++)
                {
                    values[number].Value = row[number] is not { } text ? DBNull.Value
                        : table.Columns[number].Type == "bool" ? long.Parse(text, CultureInfo.InvariantCulture)
                        : text;
                }

                await insert.ExecuteNonQueryAsync().ConfigureAwait(false);
            }
        }

        await all.CommitAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public override CatalogQueries Catalog { get; } = new(
        """
        SELECT '', m.name, p.name, p.type, 1 - p."notnull" FROM sqlite_master m, pragma_table_info(m.name) p
        WHERE m.type = 'table' ORDER BY m.name, p.cid
        """,
        """
        SELECT '', m.name, p.name FROM sqlite_master m, pragma_table_info(m.name) p
        WHERE m.type = 'table' AND p.pk > 0 ORDER BY m.name, p.pk
        """,
        """
        SELECT '', m.name, p.id, p."from", '', p."table", p."to" FROM sqlite_master m, pragma_foreign_key_list(m.name) p
        WHERE m.type = 'table' ORDER BY m.name, p.id, p.seq
        """);

    /// <inheritdoc/>
    public override string CatalogType(string type) => CatalogTypes.Fill(new Dictionary<string, string> { ["int"] = "INTEGER", ["bigint"] = "BIGINT", ["bool"] = "BOOLEAN", ["date"] = "DATE", ["datetime"] = "DATETIME", ["text"] = "VARCHAR{0}", ["decimal"] = "DECIMAL{0}", ["moment"] = "DATETIME" }, type);
}
