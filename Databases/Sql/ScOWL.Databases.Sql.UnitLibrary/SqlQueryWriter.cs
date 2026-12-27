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
        string distinct = query.IsDistinct ? "DISTINCT " : string.Empty;
        string projection = string.Join(", ", query.Projection.Select(output => WriteOutput(output, dialect)));
        string blocks = string.Join("\nUNION\n", query.Blocks.Select(block => WriteBlock(block, dialect, parameters)));
        string text = $"SELECT {distinct}{projection}\nFROM (\n{blocks}\n) AS q";

        if (query.Grouping is { Count: > 0 })
        {
            text += "\nGROUP BY " + string.Join(", ", query.Grouping.Select(WriteSlotName));
        }

        bool hasPaging = query.Offset > 0 || query.Limit is not null;
        if (query.Order.Count > 0)
        {
            text += "\nORDER BY " + string.Join(", ", query.Order.Select(order => $"{WriteOutput(order.Output, dialect)}{(order.IsDescending ? " DESC" : string.Empty)}"));
        }
        else if (hasPaging)
        {
            text += "\nORDER BY 1";
        }

        return new SqlStatement(hasPaging ? $"{text}\n{dialect.WritePaging(query.Offset, query.Limit)}" : text, parameters);
    }

    private static string WriteSlotName(int slot) => $"q.s{slot}";

    private static string WriteOutput(Output output, SqlDialect dialect) => output switch
    {
        SlotOutput slot => WriteSlotName(slot.Slot),
        RowCountOutput => dialect.WriteRowCount(),
        AggregateOutput aggregate => dialect.WriteAggregate(aggregate.Function, WriteSlotName(aggregate.Slot), aggregate.IsDistinct),
        _ => throw new NotSupportedException($"Unknown output {output.GetType().Name}."),
    };

    private static string WriteBlock(SelectBlock block, SqlDialect dialect, List<object> parameters)
    {
        string slots = string.Join(", ", block.Slots.Select((slot, number) => $"{WriteSlot(slot, dialect)} AS s{number}"));
        string tables = string.Join(", ", block.Tables.Select(use => $"{WriteTable(use.Table, dialect)} AS {use.Alias}"));
        string where = block.Conditions.Count == 0
            ? string.Empty
            : "\nWHERE " + string.Join("\n  AND ", block.Conditions.Select(condition => WriteCondition(condition, dialect, parameters)));
        return $"SELECT DISTINCT {slots}\nFROM {tables}{where}";
    }

    // An empty slot reads no row of a column of the right type. A plain NULL has no type, and in a
    // UNION of three or more blocks some databases then guess wrong.
    private static string WriteSlot(Slot slot, SqlDialect dialect) => slot switch
    {
        ColumnSlot filled => WriteColumn(filled.Column, dialect),
        EmptySlot empty => $"(SELECT e.{dialect.QuoteIdentifier(empty.Column)} FROM {WriteTable(empty.Table, dialect)} AS e WHERE 1 = 0)",
        _ => throw new NotSupportedException($"Unknown slot {slot.GetType().Name}."),
    };

    private static string WriteTable(TableName table, SqlDialect dialect) =>
        table.Schema is null
            ? dialect.QuoteIdentifier(table.Name)
            : $"{dialect.QuoteIdentifier(table.Schema)}.{dialect.QuoteIdentifier(table.Name)}";

    private static string WriteColumn(ColumnReference column, SqlDialect dialect) =>
        $"{column.Alias}.{dialect.QuoteIdentifier(column.Column)}";

    private static string WriteCondition(Condition condition, SqlDialect dialect, List<object> parameters) => condition switch
    {
        HasValue present => $"{WriteColumn(present.Column, dialect)} IS NOT NULL",
        Comparison comparison => $"{WriteOperand(comparison.Left, dialect, parameters)} {WriteOperator(comparison.Operator)} {WriteOperand(comparison.Right, dialect, parameters)}",
        _ => throw new NotSupportedException($"Unknown condition {condition.GetType().Name}."),
    };

    private static string WriteOperand(Operand operand, SqlDialect dialect, List<object> parameters)
    {
        switch (operand)
        {
            case ColumnOperand column:
                return WriteColumn(column.Column, dialect);
            case ValueOperand value:
                parameters.Add(value.Value);
                return "?";
            default:
                throw new NotSupportedException($"Unknown operand {operand.GetType().Name}.");
        }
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
