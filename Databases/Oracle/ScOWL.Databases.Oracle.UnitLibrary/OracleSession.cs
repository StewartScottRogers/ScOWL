using System.Globalization;
using System.Text;
using System.Text.Json;
using ScOWL.Databases.Abstractions;
using ScOWL.Databases.Odbc;
using ScOWL.Databases.Sql;

namespace ScOWL.Databases.Oracle;

/// <summary>An open connection that Oracle itself keeps from changing any row.</summary>
internal sealed class OracleSession(OdbcConnection connection) : IDatabaseSession
{
    private const string ColumnsQuery = """
        SELECT c.OWNER, c.TABLE_NAME, c.COLUMN_NAME, c.DATA_TYPE, c.DATA_PRECISION, c.DATA_SCALE, c.CHAR_LENGTH,
            CASE WHEN c.OWNER = SYS_CONTEXT('USERENV', 'CURRENT_SCHEMA') THEN 1 ELSE 0 END
        FROM ALL_TAB_COLUMNS c
        JOIN ALL_USERS u ON u.USERNAME = c.OWNER
        WHERE u.ORACLE_MAINTAINED = 'N'
        ORDER BY c.OWNER, c.TABLE_NAME, c.COLUMN_ID
        """;

    private const string PrimaryKeysQuery = """
        SELECT k.OWNER, k.TABLE_NAME, c.COLUMN_NAME
        FROM ALL_CONSTRAINTS k
        JOIN ALL_USERS u ON u.USERNAME = k.OWNER
        JOIN ALL_CONS_COLUMNS c ON c.OWNER = k.OWNER AND c.CONSTRAINT_NAME = k.CONSTRAINT_NAME
        WHERE u.ORACLE_MAINTAINED = 'N' AND k.CONSTRAINT_TYPE = 'P'
        ORDER BY k.OWNER, k.TABLE_NAME, c.POSITION
        """;

    private const string ForeignKeysQuery = """
        SELECT k.OWNER, k.TABLE_NAME, k.CONSTRAINT_NAME, c.COLUMN_NAME, p.OWNER, p.TABLE_NAME, p.COLUMN_NAME
        FROM ALL_CONSTRAINTS k
        JOIN ALL_USERS u ON u.USERNAME = k.OWNER
        JOIN ALL_CONS_COLUMNS c ON c.OWNER = k.OWNER AND c.CONSTRAINT_NAME = k.CONSTRAINT_NAME
        JOIN ALL_CONS_COLUMNS p ON p.OWNER = k.R_OWNER AND p.CONSTRAINT_NAME = k.R_CONSTRAINT_NAME AND p.POSITION = c.POSITION
        WHERE u.ORACLE_MAINTAINED = 'N' AND k.CONSTRAINT_TYPE = 'R'
        ORDER BY k.OWNER, k.TABLE_NAME, k.CONSTRAINT_NAME, c.POSITION
        """;

    // Oracle's driver leaves out what comes after 64 KB of SQL, without a word.
    private const int LongestStatement = 65_000;

    private TableColumn[]? _columns;
    private NameResolver? _names;
    private ColumnTypes? _types;

    private TableColumn[] Columns => _columns ??= [.. connection.Query(ColumnsQuery, [], CancellationToken.None).Select(TableColumn.Read)];

    public IReadOnlyList<DatabaseColumn> ReadColumns() => [.. Columns.Select(column => column.Column)];

    public bool HoldsTexts(TableName table, string column)
    {
        TableName resolved = Names.Resolve(table);
        return IsText(Types.Find(resolved, Names.Resolve(resolved, column)));
    }

    private NameResolver Names => _names ??= new NameResolver([.. Columns.Select(column => new VisibleColumn(column.Column, column.NeedsNoSchema))]);

    private ColumnTypes Types => _types ??= new ColumnTypes(Columns);

    public DatabaseKeys ReadKeys() =>
        KeyRows.Read(connection.Query(PrimaryKeysQuery, [], CancellationToken.None), connection.Query(ForeignKeysQuery, [], CancellationToken.None));

    public DatabaseStatement Explain(RelationalQuery query) => Write(query).Statement;

    public IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken)
    {
        (DatabaseStatement statement, ColumnType[] wanted, bool hasLongTexts) = Write(query);
        return connection.Query(statement.Text, statement.Values, cancellationToken)
            .Select(row => row.Zip(wanted, (value, type) => Convert(value, type, hasLongTexts)).ToArray());
    }

    private (DatabaseStatement Statement, ColumnType[] Wanted, bool HasLongTexts) Write(RelationalQuery query)
    {
        ColumnTypes types = Types;
        RelationalQuery resolved = Names.Resolve(query);
        bool hasLongTexts = HasLongTexts(resolved, types);
        SqlStatement statement = SqlQueryWriter.Write(resolved, new OracleDialect(types, hasLongTexts));
        ColumnType[] wanted = [.. resolved.Projection.Select(output => TypeOf(output, resolved, types))];

        string text = hasLongTexts ? WriteLongTexts(statement.Text, wanted) : statement.Text;
        if (Encoding.UTF8.GetByteCount(text) > LongestStatement)
        {
            throw new DatabaseException("The question is too large for Oracle's ODBC driver, which takes at most 64 KB of SQL. Ask a smaller one.");
        }

        // Oracle's driver takes neither long whole numbers nor truths.
        object[] parameters = [.. statement.Parameters.Select(value => value switch
        {
            long whole => (decimal)whole,
            bool truth => truth ? 1m : 0m,
            _ => value,
        })];
        return (new DatabaseStatement(text, parameters), wanted, hasLongTexts);
    }

    public void Dispose() => connection.Dispose();

    // Oracle's driver cannot hand over a large JSON value, only the text of one. It cuts or damages a long text that has emoji,
    // so all but the plainest letters are written as numbers. Making the text comes last, because Oracle compares and sorts
    // JSON but no long texts. The numbers of the rows keep them in order.
    private static string WriteLongTexts(string query, ColumnType[] types)
    {
        string columns = string.Join(", ", types.Select((_, number) => $"c{number}"));
        string texts = string.Join(", ", types.Select((type, number) => IsText(type) ? $"JSON_SERIALIZE(b.c{number} RETURNING CLOB ASCII)" : $"b.c{number}"));
        return $"WITH a ({columns}) AS (\n{query}\n), b AS (SELECT a.*, ROWNUM AS n FROM a)\nSELECT {texts} FROM b ORDER BY b.n";
    }

    private static bool IsText(ColumnType type) => type is ColumnType.Text or ColumnType.PaddedText or ColumnType.LongText;

    // The texts of an inner query are written for the whole question, so its long texts count too.
    private static bool HasLongTexts(RelationalQuery query, ColumnTypes types) => query.Blocks.Any(block =>
        block.Slots.Any(slot => IsLongText(slot, block, types))
        || block.Tables.Any(use => use.Query is not null && HasLongTexts(use.Query, types)));

    private static bool IsLongText(Slot slot, SelectBlock block, ColumnTypes types) => slot switch
    {
        TextSlot or EmptyTextSlot => true,
        ColumnSlot filled => RelationalQuery.OriginOf(block.Tables, filled.Column) is (TableName table, string column) && types.Find(table, column) == ColumnType.LongText,
        EmptySlot empty => types.Find(empty.Table, empty.Column) == ColumnType.LongText,
        _ => false,
    };

    // Oracle has one type for all exact numbers, and the texts of an answer can be JSON. Only the question knows what they are.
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
            return ColumnType.WholeNumber;
        }

        ColumnType type = query.Blocks[0].Slots[slot.Value] switch
        {
            ConstantSlot => ColumnType.WholeNumber,
            TextSlot or EmptyTextSlot => ColumnType.LongText,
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

    private static object? Convert(object? value, ColumnType wanted, bool hasLongTexts) => (wanted, value) switch
    {
        (_, string json) when hasLongTexts && IsText(wanted) => ReadJson(json),
        (ColumnType.WholeNumber, decimal number) when decimal.Truncate(number) == number && number is >= long.MinValue and <= long.MaxValue => (long)number,
        (ColumnType.RealNumber, decimal number) => (double)number,
        (ColumnType.WholeNumber or ColumnType.ExactNumber or ColumnType.RealNumber, string number) => double.Parse(number, CultureInfo.InvariantCulture),
        (ColumnType.Truth, decimal number) => number != 0,

        // A DATE has a time in Oracle, and it is midnight when only the date is meant.
        (ColumnType.Day, DateTime moment) when moment.TimeOfDay == TimeSpan.Zero => DateOnly.FromDateTime(moment),
        (ColumnType.MomentWithOffset, DateTime moment) => DateTime.SpecifyKind(moment, DateTimeKind.Utc),
        _ => value,
    };

    private static string? ReadJson(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return document.RootElement.GetString();
    }
}
