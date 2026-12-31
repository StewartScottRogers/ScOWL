using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Odbc;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.SqlServer;

/// <summary>An open connection to SQL Server that runs only SELECT statements ScOWL wrote itself.</summary>
internal sealed class SqlServerSession : IDatabaseSession
{
    private const string ColumnsQuery = "SELECT TABLE_SCHEMA, TABLE_NAME, COLUMN_NAME, DATA_TYPE FROM INFORMATION_SCHEMA.COLUMNS";

    // SCHEMA_NAME() is where SQL Server looks for a table that is named without a schema.
    // INFORMATION_SCHEMA leaves out the views of SQL Server itself, and synonyms.
    private const string TypesQuery = """
        SELECT CASE WHEN n.schema_id = SCHEMA_ID() THEN 1 ELSE 0 END, SCHEMA_NAME(n.schema_id), n.name, c.name, ISNULL(TYPE_NAME(c.system_type_id), '')
        FROM (
            SELECT object_id, schema_id, name FROM sys.all_objects WHERE type IN ('U', 'V')
            UNION ALL
            SELECT OBJECT_ID(base_object_name), schema_id, name FROM sys.synonyms
        ) AS n JOIN sys.all_columns AS c ON c.object_id = n.object_id
        """;

    private readonly OdbcConnection _connection;
    private readonly Lazy<Dictionary<(string? Schema, string Table, string Column), ColumnType>> _types;
    private readonly SqlServerDialect _dialect;

    internal SqlServerSession(OdbcConnection connection)
    {
        _connection = connection;
        _types = new(ReadTypes);
        _dialect = new((table, column) => _types.Value.GetValueOrDefault(KeyOf(table.Schema, table.Name, column)));
    }

    public IReadOnlyList<DatabaseColumn> ReadColumns() =>
        _connection.Query(ColumnsQuery, [], CancellationToken.None)
            .Select(row => new DatabaseColumn(new TableName((string)row[0]!, (string)row[1]!), (string)row[2]!, (string)row[3]!))
            .ToArray();

    public DatabaseStatement Explain(RelationalQuery query)
    {
        SqlStatement statement = SqlQueryWriter.Write(query, _dialect);
        return new(statement.Text, statement.Parameters);
    }

    public IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken)
    {
        SqlStatement statement = SqlQueryWriter.Write(query, _dialect);
        return _connection.Query(statement.Text, statement.Parameters, cancellationToken);
    }

    public void Dispose() => _connection.Dispose();

    private Dictionary<(string? Schema, string Table, string Column), ColumnType> ReadTypes()
    {
        Dictionary<(string?, string, string), ColumnType> types = [];
        foreach (IReadOnlyList<object?> row in _connection.Query(TypesQuery, [], CancellationToken.None))
        {
            (string schema, string table, string column) = ((string)row[1]!, (string)row[2]!, (string)row[3]!);
            ColumnType type = ReadType((string)row[4]!);
            types[KeyOf(schema, table, column)] = type;
            if ((long)row[0]! == 1)
            {
                types[KeyOf(null, table, column)] = type;
            }
        }

        return types;
    }

    private static ColumnType ReadType(string dataType) => dataType switch
    {
        "char" or "varchar" or "text" or "nchar" or "nvarchar" or "ntext" => ColumnType.Text,
        "tinyint" or "smallint" or "int" or "bigint" => ColumnType.WholeNumber,
        "decimal" or "numeric" or "money" or "smallmoney" or "real" or "float" => ColumnType.Number,
        "bit" => ColumnType.Truth,
        "date" or "datetime" or "datetime2" or "smalldatetime" or "datetimeoffset" => ColumnType.Moment,
        "uniqueidentifier" => ColumnType.Identifier,
        _ => ColumnType.Other,
    };

    private static (string?, string, string) KeyOf(string? schema, string table, string column) =>
        (schema?.ToUpperInvariant(), table.ToUpperInvariant(), column.ToUpperInvariant());
}
