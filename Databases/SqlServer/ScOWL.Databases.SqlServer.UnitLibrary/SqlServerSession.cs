using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Odbc;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.SqlServer;

/// <summary>An open connection to SQL Server that runs only SELECT statements ScOWL wrote itself.</summary>
internal sealed class SqlServerSession(OdbcConnection connection) : IDatabaseSession
{
    private const string ColumnsQuery = "SELECT TABLE_SCHEMA, TABLE_NAME, COLUMN_NAME, DATA_TYPE FROM INFORMATION_SCHEMA.COLUMNS";

    private static readonly SqlServerDialect Dialect = new();

    public IReadOnlyList<DatabaseColumn> ReadColumns() =>
        connection.Query(ColumnsQuery, [], CancellationToken.None)
            .Select(row => new DatabaseColumn(new TableName((string)row[0]!, (string)row[1]!), (string)row[2]!, (string)row[3]!))
            .ToArray();

    public IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken)
    {
        SqlStatement statement = SqlQueryWriter.Write(query, Dialect);
        return connection.Query(statement.Text, statement.Parameters, cancellationToken);
    }

    public void Dispose() => connection.Dispose();
}
