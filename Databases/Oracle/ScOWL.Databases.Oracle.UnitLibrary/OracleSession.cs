using System.Globalization;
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

    private TableColumn[]? _columns;
    private NameResolver? _names;
    private ColumnTypes? _types;

    private TableColumn[] Columns => _columns ??= [.. connection.Query(ColumnsQuery, [], CancellationToken.None).Select(TableColumn.Read)];

    public IReadOnlyList<DatabaseColumn> ReadColumns() => [.. Columns.Select(column => column.Column)];

    public IEnumerable<IReadOnlyList<object?>> Run(RelationalQuery query, CancellationToken cancellationToken)
    {
        _names ??= new NameResolver([.. Columns.Select(column => new VisibleColumn(column.Column, column.NeedsNoSchema))]);
        _types ??= new ColumnTypes(Columns);
        RelationalQuery resolved = _names.Resolve(query);
        bool hasLongTexts = resolved.Blocks.Any(block => block.Slots.Any(slot => IsLongText(slot, block, _types)));
        SqlStatement statement = SqlQueryWriter.Write(resolved, new OracleDialect(_types, hasLongTexts));
        ColumnType[] wanted = [.. resolved.Projection.Select(output => TypeOf(output, resolved, _types))];

        // Oracle's driver takes neither long whole numbers nor truths.
        object[] parameters = [.. statement.Parameters.Select(value => value switch
        {
            long whole => (decimal)whole,
            bool truth => truth ? 1m : 0m,
            _ => value,
        })];
        return connection.Query(statement.Text, parameters, cancellationToken)
            .Select(row => row.Zip(wanted, (value, type) => Convert(value, type, hasLongTexts)).ToArray());
    }

    public void Dispose() => connection.Dispose();

    private static bool IsLongText(Slot slot, SelectBlock block, ColumnTypes types) => slot switch
    {
        TextSlot or EmptyTextSlot => true,
        ColumnSlot filled => types.Find(block.Tables.First(use => use.Alias == filled.Column.Alias).Table, filled.Column.Column) == ColumnType.LongText,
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
        (ColumnType.Text or ColumnType.PaddedText or ColumnType.LongText, string json) when hasLongTexts => ReadJson(json),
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
