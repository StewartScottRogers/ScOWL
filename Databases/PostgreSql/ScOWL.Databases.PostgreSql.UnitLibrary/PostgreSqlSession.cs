using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.PostgreSql;

/// <summary>An open connection that PostgreSQL itself keeps from changing anything.</summary>
internal sealed class PostgreSqlSession(PostgreSqlConnection connection) : IDatabaseSession
{
    // Ordinary, partitioned and foreign tables, views and materialized views. The standard INFORMATION_SCHEMA leaves out the last kind.
    private const string ColumnsQuery = """
        SELECT n.nspname, c.relname, a.attname, pg_catalog.format_type(a.atttypid, a.atttypmod), pg_catalog.pg_table_is_visible(c.oid)
        FROM pg_catalog.pg_attribute AS a
        JOIN pg_catalog.pg_class AS c ON c.oid = a.attrelid
        JOIN pg_catalog.pg_namespace AS n ON n.oid = c.relnamespace
        WHERE c.relkind IN ('r', 'p', 'f', 'v', 'm') AND a.attnum > 0 AND NOT a.attisdropped
          AND n.nspname <> 'information_schema' AND NOT starts_with(n.nspname::text, 'pg_')
          AND pg_catalog.has_schema_privilege(n.oid, 'USAGE') AND pg_catalog.has_column_privilege(c.oid, a.attnum, 'SELECT')
        ORDER BY n.nspname, c.relname, a.attnum
        """;

    private VisibleColumn[]? _columns;
    private NameResolver? _names;
    private PostgreSqlDialect? _dialect;

    public IReadOnlyList<DatabaseColumn> ReadColumns() => [.. Columns.Select(column => column.Column)];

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
        _names ??= new NameResolver(Columns);
        _dialect ??= new PostgreSqlDialect(new ColumnTypes(Columns));
        return SqlQueryWriter.Write(_names.Resolve(query), _dialect);
    }

    public void Dispose() => connection.Dispose();

    private VisibleColumn[] Columns => _columns ??= connection.Query(ColumnsQuery, [], CancellationToken.None)
        .Select(row => new VisibleColumn(new DatabaseColumn(new TableName((string)row[0]!, (string)row[1]!), (string)row[2]!, (string)row[3]!), (bool)row[4]!))
        .ToArray();
}
