using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sql;

/// <summary>
/// Finds the real names of tables and columns. To PostgreSQL and Firebird, a quoted <c>"Customer"</c> and <c>"customer"</c>
/// are two tables. Names made without quotes are in small letters in the first, and in capitals in the second. So an ontology that names <c>Sales.Customer</c> would
/// find nothing. A name that is there exactly is always taken. Otherwise, one that differs only in capitals is taken,
/// if there is only one.
/// <para>
/// A name such as <c>Person.Address</c> reads as a table in a schema. Where there is no such table, the whole of it is looked
/// for as the name of one table. Only names that the database itself listed are taken in its place.
/// </para>
/// </summary>
internal sealed class NameResolver
{
    private readonly Func<CancellationToken, IEnumerable<(TableName Table, bool NeedsNoSchema)>> _readTables;
    private ILookup<string, (TableName Table, bool NeedsNoSchema)>? _tables;
    private CancellationToken _cancellation;

    // Null for a database that reads names in its own way, so that only whole names with a dot are looked for.
    private readonly ILookup<string, VisibleColumn>? _columns;

    internal NameResolver(IReadOnlyList<VisibleColumn> columns)
        : this(_ => columns.Select(column => (column.Column.Table, column.NeedsNoSchema))) =>
        _columns = columns.ToLookup(column => column.Column.Table.Name, StringComparer.OrdinalIgnoreCase);

    /// <summary>For a database that finds names itself, whatever their capitals. It changes nothing but a whole name with a dot.</summary>
    /// <param name="readTables">
    /// Lists the tables, each with whether it is found without its schema. Asked only when a name has a schema. It gets what stops
    /// the question.
    /// </param>
    internal NameResolver(Func<CancellationToken, IEnumerable<(TableName Table, bool NeedsNoSchema)>> readTables) => _readTables = readTables;

    internal RelationalQuery Resolve(RelationalQuery query, CancellationToken cancellationToken = default)
    {
        _cancellation = cancellationToken;
        return query with { Blocks = [.. query.Blocks.Select(Resolve)] };
    }

    internal TableName Resolve(TableName table)
    {
        if (_columns is null && table.Schema is null)
        {
            return table;
        }

        TableName[] candidates = Find(table);
        if (candidates.Length == 0 && table.Schema is not null)
        {
            TableName whole = new(null, table.ToString());
            TableName[] called = Find(whole);
            return called.Contains(whole) ? whole : called.Length == 1 ? called[0] : table;
        }

        return _columns is null || candidates.Contains(table) || candidates.Length != 1 ? table : candidates[0];
    }

    // A read that fails or is stopped is not kept, so the next question reads again.
    private TableName[] Find(TableName table) => (_tables ??= _readTables(_cancellation).Distinct().ToLookup(found => found.Table.Name, StringComparer.OrdinalIgnoreCase))[table.Name]
        .Where(found => table.Schema is null ? found.NeedsNoSchema : IsSame(table.Schema, found.Table.Schema!))
        .Select(found => table.Schema is null ? new TableName(null, found.Table.Name) : found.Table)
        .Distinct()
        .ToArray();

    internal string Resolve(TableName resolvedTable, string column)
    {
        if (_columns is null)
        {
            return column;
        }

        string[] candidates = _columns[resolvedTable.Name]
            .Where(candidate => resolvedTable.Schema is null ? candidate.NeedsNoSchema : candidate.Column.Table.Schema == resolvedTable.Schema)
            .Where(candidate => candidate.Column.Table.Name == resolvedTable.Name && IsSame(candidate.Column.Name, column))
            .Select(candidate => candidate.Column.Name)
            .ToArray();
        return candidates.Contains(column) || candidates.Length != 1 ? column : candidates[0];
    }

    private SelectBlock Resolve(SelectBlock block)
    {
        TableUse[] tables = [.. block.Tables.Select(ResolveUse)];
        return new SelectBlock(
            tables,
            [.. block.Conditions.Select(condition => Resolve(condition, tables))],
            [.. block.Slots.Select(slot => Resolve(slot, tables))]);
    }

    private TableUse ResolveUse(TableUse use) => use.Query is null
        ? use with { Table = Resolve(use.Table) }
        : use with { Query = use.Query with { Blocks = [.. use.Query.Blocks.Select(Resolve)] } };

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
            case IsWholeNumber whole:
                return new IsWholeNumber(Resolve(whole.Number, visible));
            case IsNumberText number:
                return number with { Text = Resolve(number.Text, visible) };
            case AllOf all:
                return new AllOf([.. all.Conditions.Select(part => Resolve(part, visible))]);
            case AnyOf any:
                return new AnyOf([.. any.Conditions.Select(part => Resolve(part, visible))]);
            case Not not:
                return new Not(Resolve(not.Condition, visible));
            case NoneExist none:
                TableUse[] inner = [.. none.Tables.Select(ResolveUse)];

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
        ReplacedTextOperand replaced => replaced with { Text = Resolve(replaced.Text, visible) },
        TextNumberOperand number => number with { Text = Resolve(number.Text, visible) },
        AbsoluteOperand absolute => absolute with { Number = Resolve(absolute.Number, visible) },
        RoundedOperand rounded => rounded with { Number = Resolve(rounded.Number, visible) },
        DatePartOperand part => part with { Date = Resolve(part.Date, visible) },
        ArithmeticOperand arithmetic => arithmetic with { Left = Resolve(arithmetic.Left, visible), Right = Resolve(arithmetic.Right, visible) },
        ValueOperand => operand,
        _ => throw new NotSupportedException($"Unknown operand {operand.GetType().Name}."),
    };

    // The columns of an inner query are named by ScOWL.
    private ColumnReference Resolve(ColumnReference column, TableUse[] visible)
    {
        TableUse found = visible.First(use => use.Alias == column.Alias);
        return found.Query is null ? column with { Column = Resolve(found.Table, column.Column) } : column;
    }

    private static bool IsSame(string first, string second) => first.Equals(second, StringComparison.OrdinalIgnoreCase);
}
