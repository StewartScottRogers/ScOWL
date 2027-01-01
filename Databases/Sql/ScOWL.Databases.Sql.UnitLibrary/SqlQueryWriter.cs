using System.Globalization;
using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sql;

/// <summary>Writes a <see cref="RelationalQuery"/> as SQL. It can write nothing but a SELECT.</summary>
public static class SqlQueryWriter
{
    /// <summary>Writes a query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="dialect">The database's own ways.</param>
    /// <returns>The SQL and its values.</returns>
    public static SqlStatement Write(RelationalQuery query, SqlDialect dialect)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(dialect);

        List<object> parameters = [];
        string text = WriteQuery(query, dialect, parameters, isInner: false);
        return new SqlStatement(text, parameters);
    }

    private static string WriteQuery(RelationalQuery query, SqlDialect dialect, List<object> parameters, bool isInner)
    {
        string distinct = query.IsDistinct ? "DISTINCT " : string.Empty;
        // The names of an inner query's columns are quoted, as where they are read. Oracle and Firebird turn others into capitals.
        string projection = string.Join(", ", query.Projection.Select((output, number) =>
            WriteOutput(output, dialect) + (isInner ? $" AS {dialect.QuoteIdentifier($"c{number}")}" : string.Empty)));
        string blocks = string.Join("\nUNION\n", query.Blocks.Select(block => WriteBlock(block, dialect, parameters)));
        string text = $"SELECT {distinct}{projection}\nFROM (\n{blocks}\n){dialect.BeforeTableAlias}q";

        if (query.Grouping is { Count: > 0 })
        {
            text += "\nGROUP BY " + string.Join(", ", query.Grouping.Select(WriteSlotName));
        }

        if (query.GroupConditions.Count > 0)
        {
            text += "\nHAVING " + string.Join(" AND ", query.GroupConditions.Select(condition => WriteGroupCondition(query, condition, dialect, parameters)));
        }

        bool hasPaging = query.Offset > 0 || query.Limit is not null;
        if (query.Order.Count > 0)
        {
            text += "\nORDER BY " + string.Join(", ", query.Order.Select(order => $"{WriteOutput(order.Output, dialect)}{dialect.WriteDirection(order.IsDescending)}"));
        }
        else if (hasPaging)
        {
            text += "\nORDER BY 1";
        }

        return hasPaging ? $"{text}\n{dialect.WritePaging(query.Offset, query.Limit)}" : text;
    }

    private static string WriteSlotName(int slot) => $"q.s{slot}";

    private static string WriteOutput(Output output, SqlDialect dialect) => output switch
    {
        SlotOutput slot => WriteSlotName(slot.Slot),
        RowCountOutput => dialect.WriteRowCount(),
        AggregateOutput { IsZeroWhenEmpty: true } aggregate => $"COALESCE({dialect.WriteAggregate(aggregate.Function, WriteSlotName(aggregate.Slot), aggregate.IsDistinct)}, 0)",
        AggregateOutput aggregate => dialect.WriteAggregate(aggregate.Function, WriteSlotName(aggregate.Slot), aggregate.IsDistinct),
        _ => throw new NotSupportedException($"Unknown output {output.GetType().Name}."),
    };

    private static string WriteBlock(SelectBlock block, SqlDialect dialect, List<object> parameters)
    {
        string slots = string.Join(", ", block.Slots.Select((slot, number) => $"{WriteSlot(slot, block.Tables, dialect, parameters)} AS s{number}"));
        return $"SELECT DISTINCT {slots}\n{WriteTablesAndConditions(block.Tables, block.Conditions, [], dialect, parameters)}";
    }

    private static string WriteTablesAndConditions(IReadOnlyList<TableUse> tables, IReadOnlyList<Condition> conditions, IReadOnlyList<TableUse> outerTables, SqlDialect dialect, List<object> parameters)
    {
        // The inner tables come first, because their aliases hide the outer ones.
        TableUse[] visible = [.. tables, .. outerTables];
        // Values go with the SQL in the order they stand there, so the FROM is written before the conditions.
        string from = "FROM " + string.Join(", ", tables.Select(use => $"{WriteSource(use, dialect, parameters)}{dialect.BeforeTableAlias}{use.Alias}"));
        return conditions.Count == 0
            ? from
            : $"{from}\nWHERE {string.Join("\n  AND ", conditions.Select(condition => WriteCondition(condition, visible, dialect, parameters)))}";
    }

    private static string WriteSlot(Slot slot, IReadOnlyList<TableUse> tables, SqlDialect dialect, List<object> parameters) => slot switch
    {
        // An inner query has written its values for an answer already.
        ColumnSlot filled when RelationalQuery.InnerOf(tables, filled.Column) is not null => WriteColumn(filled.Column, dialect),
        ColumnSlot filled => dialect.WriteColumnSlot(WriteColumn(filled.Column, dialect), tables.First(use => use.Alias == filled.Column.Alias).Table, filled.Column.Column),
        ConstantSlot { Number: int number } => number.ToString(CultureInfo.InvariantCulture),
        ConstantSlot => "CASE WHEN 1 = 0 THEN 0 END",
        TextSlot made => dialect.WriteTextSlot(WriteText(made.Text, dialect, parameters)),
        EmptyTextSlot => dialect.WriteTextSlot(dialect.WriteText("NULL")),
        NumberSlot made => WriteOperand(made.Number, dialect, parameters),
        EmptyNumberSlot empty => dialect.WriteNumber("NULL", empty.Kind),
        EmptySlot empty => dialect.WriteEmptySlot(WriteTable(empty.Table, dialect), empty.Table, empty.Column),
        _ => throw new NotSupportedException($"Unknown slot {slot.GetType().Name}."),
    };

    private static string WriteSource(TableUse use, SqlDialect dialect, List<object> parameters) =>
        use.Query is null ? WriteTable(use.Table, dialect) : $"(\n{WriteQuery(use.Query, dialect, parameters, isInner: true)}\n)";

    private static string WriteTable(TableName table, SqlDialect dialect) =>
        table.Schema is null
            ? dialect.QuoteIdentifier(table.Name)
            : $"{dialect.QuoteIdentifier(table.Schema)}.{dialect.QuoteIdentifier(table.Name)}";

    private static string WriteColumn(ColumnReference column, SqlDialect dialect) =>
        $"{column.Alias}.{dialect.QuoteIdentifier(column.Column)}";

    private static string WriteCondition(Condition condition, TableUse[] visible, SqlDialect dialect, List<object> parameters) => condition switch
    {
        HasValue present => $"{WriteColumn(present.Column, dialect)} IS NOT NULL",
        NoneExist none => $"NOT EXISTS (SELECT 1 {WriteTablesAndConditions(none.Tables, none.Conditions, visible, dialect, parameters)})",
        Comparison comparison => WriteComparison(comparison, visible, dialect, parameters),
        TextMatch match => dialect.WriteTextMatch(match.Place, () => WriteText(match.Whole, dialect, parameters), () => WriteText(match.Part, dialect, parameters)),
        IsWholeNumber whole => dialect.WriteIsWholeNumber(() => WriteOperand(whole.Number, dialect, parameters)),
        IsNumberText number => dialect.WriteIsNumberText(() => WriteText(number.Text, dialect, parameters), number.Kind),
        AllOf all => $"({string.Join(" AND ", all.Conditions.Select(part => WriteCondition(part, visible, dialect, parameters)))})",
        AnyOf any => $"({string.Join(" OR ", any.Conditions.Select(part => WriteCondition(part, visible, dialect, parameters)))})",
        Not not => $"NOT ({WriteCondition(not.Condition, visible, dialect, parameters)})",
        _ => throw new NotSupportedException($"Unknown condition {condition.GetType().Name}."),
    };

    private static string WriteComparison(Comparison comparison, TableUse[] visible, SqlDialect dialect, List<object> parameters)
    {
        KeyMatch match = FindMatch(comparison, visible, dialect);
        if (match == KeyMatch.Never)
        {
            return comparison.Operator == ComparisonOperator.Equal ? "1 = 0" : $"{WriteSide(comparison.Left, visible, dialect, parameters).Sql} IS NOT NULL";
        }

        ComparedSide left = WriteSide(comparison.Left, visible, dialect, parameters);
        ComparedSide right = WriteSide(comparison.Right, visible, dialect, parameters);
        string written = WriteSides(left, comparison.Operator, right, comparison.AreMoments, dialect);
        return match == KeyMatch.ByLetter ? WriteExactly(written, comparison, dialect, parameters) : written;
    }

    private static KeyMatch FindMatch(Comparison comparison, TableUse[] visible, SqlDialect dialect) =>
        comparison is { AreKeys: true, Left: ColumnOperand { Column: ColumnReference column }, Right: ValueOperand { Value: string text } }
            && RelationalQuery.OriginOf(visible, column) is (TableName table, string name)
            ? dialect.MatchKey(table, name, text)
            : KeyMatch.ByValue;

    // The comparison itself stays, so that the database can still use an index. A text that is equal but for capitals or
    // spaces, and also ends with the other one, is the other one.
    private static string WriteExactly(string written, Comparison comparison, SqlDialect dialect, List<object> parameters)
    {
        string isSame = dialect.WriteTextMatch(TextPlace.End, () => WriteText(comparison.Left, dialect, parameters), () => WriteText(comparison.Right, dialect, parameters));
        return comparison.Operator == ComparisonOperator.Equal ? $"({written} AND {isSame})" : $"({written} OR NOT ({isSame}))";
    }

    private static string WriteGroupCondition(RelationalQuery query, GroupCondition condition, SqlDialect dialect, List<object> parameters)
    {
        (TableName Table, string Column)? column = condition.Output is AggregateOutput { Function: AggregateFunction.Minimum or AggregateFunction.Maximum } aggregate
            ? query.ColumnOf(aggregate.Slot)
            : null;
        ComparedSide left = new(WriteOutput(condition.Output, dialect), column, null, IsOutput: true);
        ComparedSide right = WriteSide(condition.Value, [], dialect, parameters);
        return WriteSides(left, condition.Operator, right, condition.AreMoments, dialect);
    }

    private static string WriteSides(ComparedSide left, ComparisonOperator comparison, ComparedSide right, bool areMoments, SqlDialect dialect)
    {
        (string leftSql, string rightSql) = dialect.WriteSides(left with { IsMoment = areMoments }, comparison, right with { IsMoment = areMoments });
        return $"{leftSql} {WriteOperator(comparison)} {rightSql}";
    }

    private static ComparedSide WriteSide(Operand operand, TableUse[] visible, SqlDialect dialect, List<object> parameters)
    {
        string sql = WriteOperand(operand, dialect, parameters);
        return operand is ColumnOperand { Column: ColumnReference column }
            ? new ComparedSide(sql, RelationalQuery.OriginOf(visible, column), null, IsOutput: RelationalQuery.InnerOf(visible, column) is not null)
            : new ComparedSide(sql, null, (operand as ValueOperand)?.Value, IsMadeText: IsMadeText(operand));
    }

    private static string WriteOperand(Operand operand, SqlDialect dialect, List<object> parameters)
    {
        switch (operand)
        {
            case ColumnOperand column:
                return WriteColumn(column.Column, dialect);
            case ValueOperand value:
                parameters.Add(value.Value);
                return dialect.WriteParameter(parameters.Count, value.Value);
            case LetterCaseOperand letters:
                return dialect.WriteLetterCase(WriteText(letters.Text, dialect, parameters), letters.IsUpper);
            case ArithmeticOperand arithmetic:
                return dialect.WriteArithmetic(
                    WriteNumber(arithmetic.Left, arithmetic.Kind, dialect, parameters),
                    arithmetic.Operator,
                    WriteNumber(arithmetic.Right, arithmetic.Kind, dialect, parameters),
                    arithmetic.Kind);
            case FixedNumberOperand number:
                return dialect.WriteNumber(WriteOperand(number.Value, dialect, parameters), number.Kind);
            case AbsoluteOperand absolute:
                return dialect.WriteAbsolute(WriteNumber(absolute.Number, absolute.Kind, dialect, parameters));
            case RoundedOperand rounded:
                return dialect.WriteRounded(WriteNumber(rounded.Number, rounded.Kind, dialect, parameters));
            case TextLengthOperand length:
                return dialect.WriteNumber(dialect.WriteTextLength(WriteText(length.Text, dialect, parameters)), length.Kind);
            case DatePartOperand part:
                return dialect.WriteNumber(dialect.WriteDatePart(WriteOperand(part.Date, dialect, parameters), part.Part), part.Kind);
            case SubstringOperand part:
                return dialect.WriteSubstring(
                    () => WriteText(part.Text, dialect, parameters),
                    () => WriteNumber(part.Start, NumberKind.Whole, dialect, parameters),
                    part.Length is null ? null : () => WriteNumber(part.Length, NumberKind.Whole, dialect, parameters));
            case ReplacedTextOperand replaced:
                return dialect.WriteReplacedText(
                    () => WriteText(replaced.Text, dialect, parameters),
                    () => WriteText(replaced.Pattern, dialect, parameters),
                    () => WriteText(replaced.Replacement, dialect, parameters));
            case TextNumberOperand number:
                // Not every database leaves a cast alone in a row that the conditions leave out.
                Func<string> writeText = () => WriteText(number.Text, dialect, parameters);
                return $"CASE WHEN {dialect.WriteIsNumberText(writeText, number.Kind)} THEN {dialect.WriteTextNumber(writeText, number.Kind)} END";
            case JoinedTextOperand joined:
                return dialect.WriteJoinedText([.. joined.Parts.Select(part => WriteText(part, dialect, parameters))]);
            default:
                throw new NotSupportedException($"Unknown operand {operand.GetType().Name}.");
        }
    }

    private static bool IsMadeText(Operand operand) =>
        operand is LetterCaseOperand or JoinedTextOperand or SubstringOperand or ReplacedTextOperand;

    private static string WriteNumber(Operand operand, NumberKind kind, SqlDialect dialect, List<object> parameters)
    {
        string sql = WriteOperand(operand, dialect, parameters);
        bool isAlreadyThatKind = operand is NumberOperand inner && inner.Kind == kind;
        return isAlreadyThatKind ? sql : dialect.WriteNumber(sql, kind);
    }

    private static string WriteText(Operand operand, SqlDialect dialect, List<object> parameters)
    {
        string sql = WriteOperand(operand, dialect, parameters);
        return IsMadeText(operand) ? sql : dialect.WriteText(sql);
    }

    private static string WriteOperator(ComparisonOperator comparison) => comparison switch
    {
        ComparisonOperator.Equal => "=",
        ComparisonOperator.NotEqual => "<>",
        ComparisonOperator.Less => "<",
        ComparisonOperator.LessOrEqual => "<=",
        ComparisonOperator.Greater => ">",
        ComparisonOperator.GreaterOrEqual => ">=",
        _ => throw new NotSupportedException($"Unknown operator {comparison}."),
    };
}
