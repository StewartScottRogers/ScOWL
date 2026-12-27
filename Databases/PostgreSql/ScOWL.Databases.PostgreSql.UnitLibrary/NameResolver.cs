using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.PostgreSql;

/// <summary>
/// Finds the real names of tables and columns. To PostgreSQL, a quoted <c>"Customer"</c> and <c>"customer"</c> are two
/// tables, and names made without quotes are in small letters. So an ontology that names <c>Sales.Customer</c> would
/// find nothing. A name that is there exactly is always taken. Otherwise, one that differs only in capitals is taken,
/// if there is only one.
/// </summary>
internal sealed class NameResolver(IReadOnlyList<VisibleColumn> columns)
{
    private readonly ILookup<string, VisibleColumn> _byTable = columns.ToLookup(column => column.Column.Table.Name, StringComparer.OrdinalIgnoreCase);

    internal RelationalQuery Resolve(RelationalQuery query) => query with { Blocks = [.. query.Blocks.Select(Resolve)] };

    internal TableName Resolve(TableName table)
    {
        TableName[] candidates = _byTable[table.Name]
            .Where(column => table.Schema is null ? column.NeedsNoSchema : IsSame(table.Schema, column.Column.Table.Schema!))
            .Select(column => table.Schema is null ? new TableName(null, column.Column.Table.Name) : column.Column.Table)
            .Distinct()
            .ToArray();
        return candidates.Contains(table) || candidates.Length != 1 ? table : candidates[0];
    }

    private string Resolve(TableName resolvedTable, string column)
    {
        string[] candidates = _byTable[resolvedTable.Name]
            .Where(candidate => resolvedTable.Schema is null ? candidate.NeedsNoSchema : candidate.Column.Table.Schema == resolvedTable.Schema)
            .Where(candidate => candidate.Column.Table.Name == resolvedTable.Name && IsSame(candidate.Column.Name, column))
            .Select(candidate => candidate.Column.Name)
            .ToArray();
        return candidates.Contains(column) || candidates.Length != 1 ? column : candidates[0];
    }

    private SelectBlock Resolve(SelectBlock block)
    {
        TableUse[] tables = [.. block.Tables.Select(use => use with { Table = Resolve(use.Table) })];
        return new SelectBlock(
            tables,
            [.. block.Conditions.Select(condition => Resolve(condition, tables))],
            [.. block.Slots.Select(slot => Resolve(slot, tables))]);
    }

    private Slot Resolve(Slot slot, TableUse[] visible) => slot switch
    {
        ColumnSlot filled => new ColumnSlot(Resolve(filled.Column, visible)),
        EmptySlot empty => new EmptySlot(Resolve(empty.Table), Resolve(Resolve(empty.Table), empty.Column)),
        _ => slot,
    };

    private Condition Resolve(Condition condition, TableUse[] visible)
    {
        switch (condition)
        {
            case HasValue present:
                return new HasValue(Resolve(present.Column, visible));
            case Comparison comparison:
                return comparison with { Left = Resolve(comparison.Left, visible), Right = Resolve(comparison.Right, visible) };
            case NoneExist none:
                TableUse[] inner = [.. none.Tables.Select(use => use with { Table = Resolve(use.Table) })];

                // The inner tables come first, because their aliases hide the outer ones.
                TableUse[] visibleInside = [.. inner, .. visible];
                return new NoneExist(inner, [.. none.Conditions.Select(item => Resolve(item, visibleInside))]);
            default:
                throw new NotSupportedException($"Unknown condition {condition.GetType().Name}.");
        }
    }

    private Operand Resolve(Operand operand, TableUse[] visible) =>
        operand is ColumnOperand column ? new ColumnOperand(Resolve(column.Column, visible)) : operand;

    private ColumnReference Resolve(ColumnReference column, TableUse[] visible) =>
        column with { Column = Resolve(visible.First(use => use.Alias == column.Alias).Table, column.Column) };

    private static bool IsSame(string first, string second) => first.Equals(second, StringComparison.OrdinalIgnoreCase);
}
