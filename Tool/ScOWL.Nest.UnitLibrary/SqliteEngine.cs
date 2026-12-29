using System.Data.Common;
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
    public override string CatalogType(string type) => CatalogTypes.Fill(new Dictionary<string, string> { ["int"] = "INTEGER", ["bool"] = "BOOLEAN", ["date"] = "DATE", ["datetime"] = "DATETIME", ["text"] = "VARCHAR{0}", ["decimal"] = "DECIMAL{0}" }, type);
}
