using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sql;

/// <summary>
/// Finds the real names of tables and columns. To PostgreSQL and Firebird, a quoted <c>"Customer"</c> and <c>"customer"</c>
/// are two tables. Names made without quotes are in small letters in the first, and in capitals in the second. So an ontology that names <c>Sales.Customer</c> would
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
        TextSlot made => new TextSlot(Resolve(made.Text, visible)),
        NumberSlot made => new NumberSlot((NumberOperand)Resolve(made.Number, visible)),
        ConstantSlot or EmptyTextSlot or EmptyNumberSlot => slot,
        _ => throw new NotSupportedException($"Unknown slot {slot.GetType().Name}."),
    };

    private Condition Resolve(Condition condition, TableUse[] visible)
    {
        switch (condition)
        {
            case HasValue present:
                return new HasValue(Resolve(present.Column, visible));
            case Comparison comparison:
                return comparison with { Left = Resolve(comparison.Left, visible), Right = Resolve(comparison.Right, visible) };
            case TextMatch match:
                return match with { Whole = Resolve(match.Whole, visible), Part = Resolve(match.Part, visible) };
            case AllOf all:
                return new AllOf([.. all.Conditions.Select(part => Resolve(part, visible))]);
            case AnyOf any:
                return new AnyOf([.. any.Conditions.Select(part => Resolve(part, visible))]);
            case Not not:
                return new Not(Resolve(not.Condition, visible));
            case NoneExist none:
                TableUse[] inner = [.. none.Tables.Select(use => use with { Table = Resolve(use.Table) })];

                // The inner tables come first, because their aliases hide the outer ones.
                TableUse[] visibleInside = [.. inner, .. visible];
                return new NoneExist(inner, [.. none.Conditions.Select(item => Resolve(item, visibleInside))]);
            default:
                throw new NotSupportedException($"Unknown condition {condition.GetType().Name}.");
        }
    }

    private Operand Resolve(Operand operand, TableUse[] visible) => operand switch
    {
        ColumnOperand column => new ColumnOperand(Resolve(column.Column, visible)),
        LetterCaseOperand letters => letters with { Text = Resolve(letters.Text, visible) },
        JoinedTextOperand joined => new JoinedTextOperand([.. joined.Parts.Select(part => Resolve(part, visible))]),
        SubstringOperand part => new SubstringOperand(Resolve(part.Text, visible), Resolve(part.Start, visible), part.Length is null ? null : Resolve(part.Length, visible)),
        TextLengthOperand length => new TextLengthOperand(Resolve(length.Text, visible)),
        FixedNumberOperand => operand,
        AbsoluteOperand absolute => absolute with { Number = Resolve(absolute.Number, visible) },
        RoundedOperand rounded => rounded with { Number = Resolve(rounded.Number, visible) },
        DatePartOperand part => part with { Date = Resolve(part.Date, visible) },
        ArithmeticOperand arithmetic => arithmetic with { Left = Resolve(arithmetic.Left, visible), Right = Resolve(arithmetic.Right, visible) },
        ValueOperand => operand,
        _ => throw new NotSupportedException($"Unknown operand {operand.GetType().Name}."),
    };

    private ColumnReference Resolve(ColumnReference column, TableUse[] visible) =>
        column with { Column = Resolve(visible.First(use => use.Alias == column.Alias).Table, column.Column) };

    private static bool IsSame(string first, string second) => first.Equals(second, StringComparison.OrdinalIgnoreCase);
}
