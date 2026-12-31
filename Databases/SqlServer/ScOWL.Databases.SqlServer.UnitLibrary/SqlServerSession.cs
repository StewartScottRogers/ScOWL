using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Odbc;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.SqlServer;

/// <summary>An open connection to SQL Server that runs only SELECT statements ScOWL wrote itself.</summary>
internal sealed class SqlServerSession : IDatabaseSession
{
    private const string ColumnsQuery = "SELECT TABLE_SCHEMA, TABLE_NAME, COLUMN_NAME, DATA_TYPE FROM INFORMATION_SCHEMA.COLUMNS";

    // SCHEMA_NAME() is where SQL Server looks for a table that is named without a schema.
    private const string TextColumnsQuery = """
        SELECT CASE WHEN TABLE_SCHEMA = SCHEMA_NAME() THEN 1 ELSE 0 END, TABLE_SCHEMA, TABLE_NAME, COLUMN_NAME
        FROM INFORMATION_SCHEMA.COLUMNS WHERE DATA_TYPE IN ('char', 'varchar', 'text', 'nchar', 'nvarchar', 'ntext')
        """;

    private readonly OdbcConnection _connection;
    private readonly Lazy<HashSet<(string? Schema, string Table, string Column)>> _textColumns;
    private readonly SqlServerDialect _dialect;

    internal SqlServerSession(OdbcConnection connection)
    {
        _connection = connection;
        _textColumns = new(ReadTextColumns);
        _dialect = new((table, column) => _textColumns.Value.Contains(KeyOf(table.Schema, table.Name, column)));
    }

    public IReadOnlyList<DatabaseColumn> ReadColumns() =>
        _connection.Query(ColumnsQuery, [], CancellationToken.None)
            .Select(row => new DatabaseColumn(new TableName((string)row[0]!, (string)row[1]!), (string)row[2]!, (string)row[3]!))
            .ToArray();

    public IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken)
    {
        SqlStatement statement = SqlQueryWriter.Write(query, _dialect);
        return _connection.Query(statement.Text, statement.Parameters, cancellationToken);
    }

    public void Dispose() => _connection.Dispose();

    private HashSet<(string? Schema, string Table, string Column)> ReadTextColumns()
    {
        HashSet<(string?, string, string)> columns = [];
        foreach (IReadOnlyList<object?> row in _connection.Query(TextColumnsQuery, [], CancellationToken.None))
        {
            (string schema, string table, string column) = ((string)row[1]!, (string)row[2]!, (string)row[3]!);
            columns.Add(KeyOf(schema, table, column));
            if ((long)row[0]! == 1)
            {
                columns.Add(KeyOf(null, table, column));
            }
        }

        return columns;
    }

    private static (string?, string, string) KeyOf(string? schema, string table, string column) =>
        (schema?.ToUpperInvariant(), table.ToUpperInvariant(), column.ToUpperInvariant());
}
