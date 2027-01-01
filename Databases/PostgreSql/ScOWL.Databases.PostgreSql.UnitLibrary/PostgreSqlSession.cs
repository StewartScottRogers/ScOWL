using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.PostgreSql;

/// <summary>An open connection that PostgreSQL itself keeps from changing anything.</summary>
internal sealed class PostgreSqlSession(PostgreSqlConnection connection) : IDatabaseSession
{
    // Ordinary, partitioned and foreign tables, views and materialized views. The standard INFORMATION_SCHEMA leaves out the last kind.
    private const string ColumnsQuery = """
        SELECT n.nspname, c.relname, a.attname, pg_catalog.format_type(a.atttypid, a.atttypmod), pg_catalog.pg_table_is_visible(c.oid),
            t.typcategory IN ('S', 'E')
        FROM pg_catalog.pg_attribute AS a
        JOIN pg_catalog.pg_class AS c ON c.oid = a.attrelid
        JOIN pg_catalog.pg_namespace AS n ON n.oid = c.relnamespace
        JOIN pg_catalog.pg_type AS t ON t.oid = a.atttypid
        WHERE c.relkind IN ('r', 'p', 'f', 'v', 'm') AND a.attnum > 0 AND NOT a.attisdropped
          AND n.nspname <> 'information_schema' AND NOT starts_with(n.nspname::text, 'pg_')
          AND pg_catalog.has_schema_privilege(n.oid, 'USAGE') AND pg_catalog.has_column_privilege(c.oid, a.attnum, 'SELECT')
        ORDER BY n.nspname, c.relname, a.attnum
        """;

    private const string PrimaryKeysQuery = """
        SELECT n.nspname, t.relname, a.attname
        FROM pg_catalog.pg_constraint AS k
        JOIN pg_catalog.pg_class AS t ON t.oid = k.conrelid
        JOIN pg_catalog.pg_namespace AS n ON n.oid = t.relnamespace
        CROSS JOIN LATERAL unnest(k.conkey) WITH ORDINALITY AS u (number, place)
        JOIN pg_catalog.pg_attribute AS a ON a.attrelid = t.oid AND a.attnum = u.number
        WHERE k.contype = 'p' AND n.nspname <> 'information_schema' AND NOT starts_with(n.nspname::text, 'pg_')
        ORDER BY n.nspname, t.relname, u.place
        """;

    // A foreign key to a table in partitions has a copy for each partition.
    private const string ForeignKeysQuery = """
        SELECT n.nspname, t.relname, k.conname, a.attname, m.nspname, p.relname, b.attname
        FROM pg_catalog.pg_constraint AS k
        JOIN pg_catalog.pg_class AS t ON t.oid = k.conrelid
        JOIN pg_catalog.pg_namespace AS n ON n.oid = t.relnamespace
        JOIN pg_catalog.pg_class AS p ON p.oid = k.confrelid
        JOIN pg_catalog.pg_namespace AS m ON m.oid = p.relnamespace
        CROSS JOIN LATERAL unnest(k.conkey, k.confkey) WITH ORDINALITY AS u (number, parent, place)
        JOIN pg_catalog.pg_attribute AS a ON a.attrelid = t.oid AND a.attnum = u.number
        JOIN pg_catalog.pg_attribute AS b ON b.attrelid = p.oid AND b.attnum = u.parent
        WHERE k.contype = 'f' AND NOT EXISTS (SELECT 1 FROM pg_catalog.pg_constraint AS w WHERE w.oid = k.conparentid AND w.conrelid = k.conrelid)
        ORDER BY n.nspname, t.relname, k.conname, u.place
        """;

    private VisibleColumn[]? _columns;
    private NameResolver? _names;
    private PostgreSqlDialect? _dialect;

    // The texts and enumerations, and the domains and types of extensions that are made of them.
    private readonly HashSet<(TableName Table, string Column)> _texts = [];

    public IReadOnlyList<DatabaseColumn> ReadColumns() => [.. Columns.Select(column => column.Column)];

    public bool HoldsTexts(TableName table, string column)
    {
        TableName resolved = Names.Resolve(table);
        string name = Names.Resolve(resolved, column);
        return Columns.Any(visible => (visible.Column.Table == resolved || (resolved.Schema is null && visible.NeedsNoSchema && visible.Column.Table.Name == resolved.Name))
            && visible.Column.Name == name
            && _texts.Contains((visible.Column.Table, name)));
    }

    private NameResolver Names => _names ??= new NameResolver(Columns);

    public DatabaseKeys ReadKeys() =>
        KeyRows.Read(connection.Query(PrimaryKeysQuery, [], CancellationToken.None), connection.Query(ForeignKeysQuery, [], CancellationToken.None));

    public DatabaseStatement Explain(RelationalQuery query)
    {
        SqlStatement statement = Write(query);
        return new(statement.Text, statement.Parameters);
    }

    public IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken)
    {
        SqlStatement statement = Write(query);
        return connection.Query(statement.Text, statement.Parameters, cancellationToken);
    }

    private SqlStatement Write(RelationalQuery query)
    {
        _dialect ??= new PostgreSqlDialect(new ColumnTypes(Columns));
        return SqlQueryWriter.Write(Names.Resolve(query), _dialect);
    }

    public void Dispose() => connection.Dispose();

    private VisibleColumn[] Columns => _columns ??= connection.Query(ColumnsQuery, [], CancellationToken.None)
        .Select(ReadColumn)
        .ToArray();

    private VisibleColumn ReadColumn(IReadOnlyList<object?> row)
    {
        DatabaseColumn column = new(new TableName((string)row[0]!, (string)row[1]!), (string)row[2]!, (string)row[3]!);
        if ((bool)row[5]!)
        {
            _texts.Add((column.Table, column.Name));
        }

        return new VisibleColumn(column, (bool)row[4]!);
    }
}
