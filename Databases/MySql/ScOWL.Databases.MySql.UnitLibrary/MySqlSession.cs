using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.MySql;

/// <summary>An open connection that the server itself keeps from changing anything.</summary>
internal sealed class MySqlSession(MySqlConnection connection, string database, Func<ColumnTypes, SqlDialect> createDialect) : IDatabaseSession
{
    // To MySQL, a schema is a database. Another one on the same server can hold tables with the same names.
    private const string ColumnsQuery = """
        SELECT TABLE_SCHEMA, TABLE_NAME, COLUMN_NAME, CAST(COLUMN_TYPE AS CHAR)
        FROM INFORMATION_SCHEMA.COLUMNS
        WHERE TABLE_SCHEMA = DATABASE()
        ORDER BY TABLE_NAME, ORDINAL_POSITION
        """;

    private const string PrimaryKeysQuery = """
        SELECT TABLE_SCHEMA, TABLE_NAME, COLUMN_NAME
        FROM INFORMATION_SCHEMA.KEY_COLUMN_USAGE
        WHERE TABLE_SCHEMA = DATABASE() AND CONSTRAINT_NAME = 'PRIMARY'
        ORDER BY TABLE_NAME, ORDINAL_POSITION
        """;

    private const string ForeignKeysQuery = """
        SELECT TABLE_SCHEMA, TABLE_NAME, CONSTRAINT_NAME, COLUMN_NAME, REFERENCED_TABLE_SCHEMA, REFERENCED_TABLE_NAME, REFERENCED_COLUMN_NAME
        FROM INFORMATION_SCHEMA.KEY_COLUMN_USAGE
        WHERE TABLE_SCHEMA = DATABASE() AND REFERENCED_TABLE_NAME IS NOT NULL
        ORDER BY TABLE_NAME, CONSTRAINT_NAME, ORDINAL_POSITION
        """;

    // Of every database, so that a table in another one is not taken for a name with a dot in this one.
    private const string TablesQuery = "SELECT TABLE_SCHEMA, TABLE_NAME FROM INFORMATION_SCHEMA.TABLES";

    private DatabaseColumn[]? _columns;
    private NameResolver? _names;
    private ColumnTypes? _types;

    public IReadOnlyList<DatabaseColumn> ReadColumns() => _columns ??= connection.Query(ColumnsQuery, [], CancellationToken.None)
        .Select(row => new DatabaseColumn(new TableName((string)row[0]!, (string)row[1]!), (string)row[2]!, (string)row[3]!))
        .ToArray();

    public DatabaseKeys ReadKeys() =>
        KeyRows.Read(connection.Query(PrimaryKeysQuery, [], CancellationToken.None), connection.Query(ForeignKeysQuery, [], CancellationToken.None));

    private NameResolver Names => _names ??= new NameResolver(cancellation => connection.Query(TablesQuery, [], cancellation)
        .Select(row => new TableName((string)row[0]!, (string)row[1]!))
        .Select(table => (table, string.Equals(table.Schema, database, StringComparison.OrdinalIgnoreCase)))
        .ToArray());

    public DatabaseStatement Explain(RelationalQuery query)
    {
        query = Names.Resolve(query);
        SqlStatement statement = Write(query, _types ??= new ColumnTypes(ReadColumns(), database));
        return new(statement.Text, statement.Parameters);
    }

    public IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken)
    {
        query = Names.Resolve(query, cancellationToken);
        _types ??= new ColumnTypes(ReadColumns(), database);
        SqlStatement statement = Write(query, _types);
        ColumnType[] wanted = [.. query.Projection.Select(output => TypeOf(output, query, _types))];
        return connection.Query(statement.Text, statement.Parameters, cancellationToken)
            .Select(row => row.Zip(wanted, Convert).ToArray());
    }

    private SqlStatement Write(RelationalQuery query, ColumnTypes types) => SqlQueryWriter.Write(query, createDialect(types));

    public void Dispose() => connection.Dispose();

    // MySQL makes a decimal of the sum of whole numbers, and rounds a decimal to a whole number. The question knows better.
    private static ColumnType TypeOf(Output output, RelationalQuery query, ColumnTypes types)
    {
        int? slot = output switch
        {
            SlotOutput plain => plain.Slot,
            AggregateOutput { Function: not AggregateFunction.Count } aggregate => aggregate.Slot,
            _ => null,
        };
        if (slot is null)
        {
            return ColumnType.Other;
        }

        ColumnType type = query.Blocks[0].Slots[slot.Value] switch
        {
            NumberSlot { Number.Kind: NumberKind kind } => TypeOf(kind),
            EmptyNumberSlot { Kind: NumberKind kind } => TypeOf(kind),
            _ when query.ColumnOf(slot.Value) is (TableName table, string column) => types.Find(table, column) switch
            {
                // These arrive as what they are: a decimal, or a double.
                ColumnType.Number => ColumnType.Other,
                ColumnType found => found,
            },
            _ => ColumnType.Other,
        };
        bool isAverage = output is AggregateOutput { Function: AggregateFunction.Average };
        return isAverage && type == ColumnType.WholeNumber ? ColumnType.Number : type;
    }

    private static ColumnType TypeOf(NumberKind kind) => kind switch
    {
        NumberKind.Whole => ColumnType.WholeNumber,
        NumberKind.Exact => ColumnType.Number,
        _ => ColumnType.Other,
    };

    private static object? Convert(object? value, ColumnType wanted) => (wanted, value) switch
    {
        (ColumnType.WholeNumber, decimal number) when decimal.Truncate(number) == number && number is >= long.MinValue and <= long.MaxValue => (long)number,
        (ColumnType.Number, long number) => (decimal)number,
        (ColumnType.Number, double number) when Math.Abs(number) < (double)decimal.MaxValue => (decimal)number,
        (ColumnType.Truth, long number) => number != 0,
        _ => value,
    };
}
