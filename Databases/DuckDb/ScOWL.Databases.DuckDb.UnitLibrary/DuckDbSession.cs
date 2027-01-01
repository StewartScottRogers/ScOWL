using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.DuckDb;

/// <summary>An open DuckDB file that DuckDB itself keeps from being changed.</summary>
internal sealed class DuckDbSession(DuckDbConnection connection) : IDatabaseSession
{
    private const string ColumnsQuery = """
        SELECT schema_name, table_name, column_name, data_type
        FROM duckdb_columns()
        WHERE NOT internal AND database_name = current_database()
        ORDER BY schema_name, table_name, column_index
        """;

    private const string PrimaryKeysQuery = """
        SELECT schema_name, table_name, unnest(constraint_column_names)
        FROM duckdb_constraints()
        WHERE database_name = current_database() AND constraint_type = 'PRIMARY KEY'
        """;

    private const string ForeignKeysQuery = """
        SELECT schema_name, table_name, CAST(constraint_index AS VARCHAR), unnest(constraint_column_names), schema_name, referenced_table, unnest(referenced_column_names)
        FROM duckdb_constraints()
        WHERE database_name = current_database() AND constraint_type = 'FOREIGN KEY'
        """;

    private DatabaseColumn[]? _columns;
    private ColumnTypes? _types;
    private NameResolver? _names;

    public IReadOnlyList<DatabaseColumn> ReadColumns() => _columns ??= connection.Query(ColumnsQuery, [], CancellationToken.None)
        .Select(row => new DatabaseColumn(new TableName((string)row[0]!, (string)row[1]!), (string)row[2]!, (string)row[3]!))
        .ToArray();

    public bool HoldsTexts(TableName table, string column) => (_types ??= new ColumnTypes(ReadColumns())).HoldsTexts(Names.Resolve(table), column);

    public DatabaseKeys ReadKeys() =>
        KeyRows.Read(connection.Query(PrimaryKeysQuery, [], CancellationToken.None), connection.Query(ForeignKeysQuery, [], CancellationToken.None));

    // A table is found without its schema in main, which is where a file that is opened alone looks.
    private NameResolver Names => _names ??= new NameResolver(_ => ReadColumns().Select(column => (column.Table, column.Table.Schema == "main")));

    public DatabaseStatement Explain(RelationalQuery query)
    {
        query = Names.Resolve(query);
        SqlStatement statement = Write(query, _types ??= new ColumnTypes(ReadColumns()));
        return new(statement.Text, statement.Parameters);
    }

    public IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken)
    {
        query = Names.Resolve(query, cancellationToken);
        _types ??= new ColumnTypes(ReadColumns());
        SqlStatement statement = Write(query, _types);
        bool[] areExact = [.. query.Projection.Select(output => IsExact(output, query, _types))];
        return connection.Query(statement.Text, statement.Parameters, cancellationToken)
            .Select(row => row.Zip(areExact, (value, isExact) => isExact ? MakeExact(value) : value).ToArray());
    }

    private static SqlStatement Write(RelationalQuery query, ColumnTypes types) => SqlQueryWriter.Write(query, new DuckDbDialect(types));

    public void Dispose() => connection.Dispose();

    // DuckDB divides exact numbers, and takes their average, as real numbers. The question knows better.
    private static bool IsExact(Output output, RelationalQuery query, ColumnTypes types, bool isAveraged = false)
    {
        int? slot = output switch
        {
            SlotOutput plain => plain.Slot,
            AggregateOutput { Function: not AggregateFunction.Count } aggregate => aggregate.Slot,
            _ => null,
        };
        // A count is a whole number, and an average of whole numbers is exact.
        if (slot is null)
        {
            return isAveraged;
        }

        bool isAverage = isAveraged || output is AggregateOutput { Function: AggregateFunction.Average };
        return query.Blocks[0].Slots[slot.Value] switch
        {
            NumberSlot { Number.Kind: NumberKind kind } => IsExact(kind, isAverage),
            EmptyNumberSlot { Kind: NumberKind kind } => IsExact(kind, isAverage),
            _ when query.InnerOf(slot.Value) is (RelationalQuery inner, Output found) => IsExact(found, inner, types, isAverage),
            _ when query.ColumnOf(slot.Value) is (TableName table, string column) => types.Find(table, column) is ColumnType type
                && (type == ColumnType.ExactNumber || (isAverage && type == ColumnType.WholeNumber)),
            _ => false,
        };
    }

    private static bool IsExact(NumberKind kind, bool isAverage) => kind == NumberKind.Exact || (isAverage && kind == NumberKind.Whole);

    private static object? MakeExact(object? value) => value switch
    {
        long whole => (decimal)whole,
        double real when Math.Abs(real) < (double)decimal.MaxValue => (decimal)real,
        _ => value,
    };
}
