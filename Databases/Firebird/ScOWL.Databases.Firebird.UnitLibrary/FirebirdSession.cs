using System.Globalization;
using System.Text;
using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.Firebird;

/// <summary>An open connection that Firebird itself keeps from changing anything.</summary>
internal sealed class FirebirdSession(FirebirdConnection connection) : IDatabaseSession
{
    private const string ColumnsQuery = """
        SELECT TRIM(TRAILING FROM r.RDB$RELATION_NAME), TRIM(TRAILING FROM r.RDB$FIELD_NAME),
            f.RDB$FIELD_TYPE, f.RDB$FIELD_SUB_TYPE, f.RDB$FIELD_SCALE, f.RDB$FIELD_PRECISION, f.RDB$CHARACTER_LENGTH, f.RDB$CHARACTER_SET_ID
        FROM RDB$RELATION_FIELDS AS r
        JOIN RDB$FIELDS AS f ON f.RDB$FIELD_NAME = r.RDB$FIELD_SOURCE
        WHERE COALESCE(r.RDB$SYSTEM_FLAG, 0) = 0
        ORDER BY r.RDB$RELATION_NAME, r.RDB$FIELD_POSITION
        """;

    private const string PrimaryKeysQuery = """
        SELECT NULL, TRIM(TRAILING FROM k.RDB$RELATION_NAME), TRIM(TRAILING FROM s.RDB$FIELD_NAME)
        FROM RDB$RELATION_CONSTRAINTS AS k
        JOIN RDB$INDEX_SEGMENTS AS s ON s.RDB$INDEX_NAME = k.RDB$INDEX_NAME
        WHERE k.RDB$CONSTRAINT_TYPE = 'PRIMARY KEY'
        ORDER BY k.RDB$RELATION_NAME, s.RDB$FIELD_POSITION
        """;

    private const string ForeignKeysQuery = """
        SELECT NULL, TRIM(TRAILING FROM k.RDB$RELATION_NAME), TRIM(TRAILING FROM k.RDB$CONSTRAINT_NAME), TRIM(TRAILING FROM s.RDB$FIELD_NAME),
            NULL, TRIM(TRAILING FROM p.RDB$RELATION_NAME), TRIM(TRAILING FROM d.RDB$FIELD_NAME)
        FROM RDB$RELATION_CONSTRAINTS AS k
        JOIN RDB$REF_CONSTRAINTS AS r ON r.RDB$CONSTRAINT_NAME = k.RDB$CONSTRAINT_NAME
        JOIN RDB$RELATION_CONSTRAINTS AS p ON p.RDB$CONSTRAINT_NAME = r.RDB$CONST_NAME_UQ
        JOIN RDB$INDEX_SEGMENTS AS s ON s.RDB$INDEX_NAME = k.RDB$INDEX_NAME
        JOIN RDB$INDEX_SEGMENTS AS d ON d.RDB$INDEX_NAME = p.RDB$INDEX_NAME AND d.RDB$FIELD_POSITION = s.RDB$FIELD_POSITION
        WHERE k.RDB$CONSTRAINT_TYPE = 'FOREIGN KEY'
        ORDER BY k.RDB$RELATION_NAME, k.RDB$CONSTRAINT_NAME, s.RDB$FIELD_POSITION
        """;

    private TableColumn[]? _columns;
    private NameResolver? _names;
    private ColumnTypes? _types;

    private TableColumn[] Columns => _columns ??= [.. connection.Query(ColumnsQuery, [], CancellationToken.None).Select(TableColumn.Read)];

    public IReadOnlyList<DatabaseColumn> ReadColumns() => [.. Columns.Select(column => column.Column)];

    public bool HoldsTexts(TableName table, string column)
    {
        TableName resolved = Names.Resolve(table);
        return Types.Find(resolved, Names.Resolve(resolved, column)) == ColumnType.Text;
    }

    private NameResolver Names => _names ??= new NameResolver([.. Columns.Select(column => new VisibleColumn(column.Column, NeedsNoSchema: true))]);

    private ColumnTypes Types => _types ??= new ColumnTypes(Columns);

    public DatabaseKeys ReadKeys() =>
        KeyRows.Read(connection.Query(PrimaryKeysQuery, [], CancellationToken.None), connection.Query(ForeignKeysQuery, [], CancellationToken.None));

    public DatabaseStatement Explain(RelationalQuery query)
    {
        SqlStatement statement = Write(query).Statement;
        return new(statement.Text, statement.Parameters);
    }

    public IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken)
    {
        (SqlStatement statement, RelationalQuery resolved, ColumnTypes types) = Write(query);
        ColumnType[] wanted = [.. resolved.Projection.Select(output => TypeOf(output, resolved, types))];
        return connection.Query(statement.Text, statement.Parameters, cancellationToken)
            .Select(row => row.Zip(wanted, Convert).ToArray());
    }

    private (SqlStatement Statement, RelationalQuery Resolved, ColumnTypes Types) Write(RelationalQuery query)
    {
        RelationalQuery resolved = Names.Resolve(query);
        return (SqlQueryWriter.Write(resolved, new FirebirdDialect(Types)), resolved, Types);
    }

    public void Dispose() => connection.Dispose();

    // Texts arrive as bytes and large decimals as texts. Only the question knows what they are.
    private static ColumnType TypeOf(Output output, RelationalQuery query, ColumnTypes types)
    {
        int? slot = output switch
        {
            SlotOutput plain => plain.Slot,
            AggregateOutput { Function: not AggregateFunction.Count } aggregate => aggregate.Slot,
            _ => null,
        };
        // A count, which an average around an inner query must know to be a whole number.
        if (slot is null)
        {
            return ColumnType.WholeNumber;
        }

        ColumnType type = query.Blocks[0].Slots[slot.Value] switch
        {
            TextSlot or EmptyTextSlot => ColumnType.Text,
            NumberSlot { Number.Kind: NumberKind kind } => TypeOf(kind),
            EmptyNumberSlot { Kind: NumberKind kind } => TypeOf(kind),
            _ when query.InnerOf(slot.Value) is (RelationalQuery inner, Output found) => TypeOf(found, inner, types),
            _ when query.ColumnOf(slot.Value) is (TableName table, string column) => types.Find(table, column),
            _ => ColumnType.Other,
        };
        bool isAverage = output is AggregateOutput { Function: AggregateFunction.Average };
        return isAverage && type == ColumnType.WholeNumber ? ColumnType.ExactNumber : type;
    }

    private static ColumnType TypeOf(NumberKind kind) => kind switch
    {
        NumberKind.Whole => ColumnType.WholeNumber,
        NumberKind.Exact => ColumnType.ExactNumber,
        _ => ColumnType.RealNumber,
    };

    private static object? Convert(object? value, ColumnType wanted) => (wanted, value) switch
    {
        (ColumnType.Text, byte[] bytes) => Encoding.UTF8.GetString(bytes),
        (ColumnType.ExactNumber, long number) => (decimal)number,
        (ColumnType.ExactNumber, string number) => decimal.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal exact)
            ? exact
            : (object)double.Parse(number, CultureInfo.InvariantCulture),
        (ColumnType.RealNumber, string number) => double.Parse(number, CultureInfo.InvariantCulture),
        _ => value,
    };
}
