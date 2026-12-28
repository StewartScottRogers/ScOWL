using ScOWL.Databases.Abstractions;
using ScOWL.Mapping;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>What a variable is in one block: a shape, and the values that fill it. A fixed term needs no values.</summary>
internal sealed record BoundTerm(TermShape Shape, IReadOnlyList<Operand> Values)
{
    internal static BoundTerm Of(RdfTerm term) => new(new FixedShape(term), []);
}

/// <summary>
/// One way to make every pattern true, while the planner builds it. Adding to a block makes a new one,
/// and gives null when the result could never hold a row.
/// </summary>
internal sealed class PlanBlock
{
    internal static readonly PlanBlock Empty = new([], [], new Dictionary<string, BoundTerm>(), string.Empty);

    private readonly List<TableUse> _tables;
    private readonly List<Condition> _conditions;
    private readonly Dictionary<string, BoundTerm> _variables;

    private PlanBlock(IEnumerable<TableUse> tables, IEnumerable<Condition> conditions, IReadOnlyDictionary<string, BoundTerm> variables, string branch)
    {
        Branch = branch;
        _tables = [.. tables];
        _conditions = [.. conditions];
        _variables = new Dictionary<string, BoundTerm>(variables);
    }

    internal IReadOnlyList<TableUse> Tables => _tables;

    internal IReadOnlyList<Condition> Conditions => _conditions;

    /// <summary>Gets which side of each UNION this block took. SPARQL gives an answer again for each side it is found on.</summary>
    internal string Branch { get; }

    /// <summary>Finds what a variable is, or null when it has no value here.</summary>
    internal BoundTerm? Find(string variable) => _variables.GetValueOrDefault(variable);

    internal PlanBlock InBranch(int number) => new(_tables, _conditions, _variables, $"{Branch}/{number}");

    /// <summary>Makes sure that no row is there for any of the blocks that were made from this one.</summary>
    internal PlanBlock WithoutAny(IEnumerable<PlanBlock> extensions)
    {
        IEnumerable<NoneExist> absences = extensions.Select(extension =>
            new NoneExist([.. extension._tables.Skip(_tables.Count)], [.. extension._conditions.Skip(_conditions.Count)]));
        return new PlanBlock(_tables, _conditions.Concat(absences), _variables, Branch);
    }

    internal TableName TableOf(ColumnReference column) => _tables.First(use => use.Alias == column.Alias).Table;

    /// <summary>Makes a row of a table describe a subject and, when there is one, the value of a property.</summary>
    internal PlanBlock? With(DatabaseMapping mapping, TableMap map, ValueMap? value, Pattern pattern)
    {
        PlanBlock next = new(_tables, _conditions, _variables, Branch);
        string row = next.AddTable(map.Table);
        bool isPossible = next.Bind(pattern.Subject, IriOf(map.Subject, row))
            && (value is null || next.Bind(pattern.Object, next.ReadValue(mapping, value, row)));
        return isPossible ? next : null;
    }

    /// <summary>Makes an expression hold.</summary>
    internal PlanBlock? With(Filter filter)
    {
        PlanBlock next = new(_tables, _conditions, _variables, Branch);
        return next.Require(new ExpressionReader(this).Judge(filter.Expression)) ? next : null;
    }

    /// <summary>Gives a variable the value of an expression. Where that is an error, the variable has no value.</summary>
    internal PlanBlock With(Assignment assignment)
    {
        PlanBlock next = new(_tables, _conditions, _variables, Branch);
        if (new ExpressionReader(this).Evaluate(assignment.Value) is BoundTerm value)
        {
            next._variables.Add(assignment.Variable, value);
        }

        return next;
    }

    private static BoundTerm IriOf(IriTemplate template, string row) =>
        new(new IriShape(template), [.. template.Columns.Select(column => new ColumnOperand(new ColumnReference(row, column)))]);

    private string AddTable(TableName table)
    {
        string alias = $"t{_tables.Count}";
        _tables.Add(new TableUse(table, alias));
        return alias;
    }

    private BoundTerm ReadValue(DatabaseMapping mapping, ValueMap value, string row)
    {
        switch (value)
        {
            case ColumnValue column:
                return new BoundTerm(new LiteralShape(column.Datatype, column.Language), [new ColumnOperand(new ColumnReference(row, column.Column))]);
            case TemplateValue template:
                return IriOf(template.Template, row);
            case LinkValue link:
                TableMap parent = mapping.Find(link.ParentId);
                if (link.Joins.Count == 0)
                {
                    return IriOf(parent.Subject, row);
                }

                string parentRow = AddTable(parent.Table);
                foreach (ColumnPair join in link.Joins)
                {
                    AddEqual(new ColumnReference(row, join.Child), new ColumnReference(parentRow, join.Parent));
                }

                return IriOf(parent.Subject, parentRow);
            default:
                throw new NotSupportedException($"Unknown value map {value.GetType().Name}.");
        }
    }

    private bool Bind(QuestionTerm wanted, BoundTerm found)
    {
        // Where a column is NULL, the row says nothing.
        foreach (ColumnOperand value in found.Values.Cast<ColumnOperand>())
        {
            Add(new HasValue(value.Column));
        }

        if (wanted is Known known)
        {
            return Require(TermComparison.Compare(found, ComparisonOperator.Equal, BoundTerm.Of(known.Term)));
        }

        string name = ((Variable)wanted).Name;
        return _variables.TryAdd(name, found) || Require(TermComparison.Compare(_variables[name], ComparisonOperator.Equal, found));
    }

    /// <summary>Adds what makes something hold, or returns false when it never can.</summary>
    private bool Require(Truth truth)
    {
        if (Truth.IsNever(truth.Holds))
        {
            return false;
        }

        foreach (Condition condition in truth.Holds is AllOf all ? all.Conditions : [truth.Holds])
        {
            Add(condition);
        }

        return true;
    }

    private void AddEqual(ColumnReference first, ColumnReference second) =>
        Add(new Comparison(new ColumnOperand(first), ComparisonOperator.Equal, new ColumnOperand(second)));

    private void Add(Condition condition)
    {
        if (!_conditions.Contains(condition))
        {
            _conditions.Add(condition);
        }
    }
}
