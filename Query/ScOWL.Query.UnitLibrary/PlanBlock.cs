using ScOWL.Databases.Abstractions;
using ScOWL.Mapping;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>What a variable is in one block: a shape, and the values that fill it. A fixed term needs no values.</summary>
internal sealed record BoundTerm(TermShape Shape, IReadOnlyList<Operand> Values)
{
    /// <summary>
    /// Gets the datatype of a number whose column has none in the mapping, from what the ontology says about the property.
    /// It serves only to calculate: an answer keeps the type that the database gives.
    /// </summary>
    internal string? NumberDatatype { get; init; }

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

    /// <summary>Starts a block that knows nothing of this one, except which names of tables are taken.</summary>
    internal PlanBlock WithOnlyItsTables() => new(_tables, [], new Dictionary<string, BoundTerm>(), string.Empty);

    /// <summary>
    /// Makes sure that no row is there for any of the blocks that were started by <see cref="WithOnlyItsTables"/> and that
    /// agrees with this one. To agree, two matches need at least one variable that both give a value, and the same value for each.
    /// </summary>
    /// <param name="others">The blocks.</param>
    /// <param name="variables">The variables that count. This block may also know others, from groups around its own.</param>
    internal PlanBlock WithoutAnyLike(IEnumerable<PlanBlock> others, IReadOnlySet<string> variables)
    {
        IEnumerable<NoneExist> absences = others
            .Select(other => other.WhereItAgreesWith(this, variables))
            .OfType<PlanBlock>()
            .Select(other => new NoneExist([.. other._tables.Skip(_tables.Count)], other._conditions));
        return new PlanBlock(_tables, _conditions.Concat(absences), _variables, Branch);
    }

    private PlanBlock? WhereItAgreesWith(PlanBlock first, IReadOnlySet<string> variables)
    {
        string[] shared = [.. _variables.Keys.Where(name => variables.Contains(name) && first._variables.ContainsKey(name))];
        PlanBlock next = new(_tables, _conditions, _variables, Branch);
        bool canAgree = shared.Length > 0 && shared.All(name => next.RequireSame(first._variables[name], _variables[name]));
        return canAgree ? next : null;
    }

    internal TableName TableOf(ColumnReference column) => _tables.First(use => use.Alias == column.Alias).Table;

    /// <summary>Makes a row of a table describe a subject and, when there is one, the value of a property.</summary>
    internal PlanBlock? With(DatabaseMapping mapping, TableMap map, ValueMap? value, string? numberDatatype, Pattern pattern)
    {
        PlanBlock next = new(_tables, _conditions, _variables, Branch);
        string row = next.AddTable(map.Table);
        bool isPossible = next.Bind(pattern.Subject, IriOf(map.Subject, row))
            && (value is null || next.Bind(pattern.Object, next.ReadValue(mapping, value, row) with { NumberDatatype = numberDatatype }));
        return isPossible ? next : null;
    }

    /// <summary>Gives variables the values of one row of a list. A variable that has a value already must have the same one.</summary>
    internal PlanBlock? With(IReadOnlyList<string> names, IReadOnlyList<RdfTerm?> row)
    {
        PlanBlock next = new(_tables, _conditions, _variables, Branch);
        bool isPossible = names
            .Zip(row)
            .All(cell => cell.Second is null || next.Give(cell.First, BoundTerm.Of(cell.Second)));
        return isPossible ? next : null;
    }

    /// <summary>Makes an expression hold.</summary>
    internal PlanBlock? With(Filter filter)
    {
        PlanBlock next = new(_tables, _conditions, _variables, Branch);
        return next.Require(new ExpressionReader(this).Judge(filter.Expression)) ? next : null;
    }

    /// <summary>
    /// Gives a variable the value of an expression. Where that is an error, the variable has no value. Only a row can
    /// tell whether a divisor is zero, so a division makes two blocks: one for the rows with a value, and one for the others.
    /// </summary>
    internal IEnumerable<PlanBlock> With(Assignment assignment)
    {
        if (new ExpressionReader(this).Evaluate(assignment.Value) is not BoundTerm value)
        {
            return [this];
        }

        ThrowIfTooLarge(assignment, value);
        PlanBlock with = new(_tables, _conditions, _variables, Branch);
        with._variables.Add(assignment.Variable, value);
        Condition[] needed = value.Values
            .SelectMany(Arithmetic.DivisorsOf)
            .Select(ExpressionReader.IsNotZero)
            .Where(condition => !_conditions.Contains(condition))
            .ToArray();
        if (needed.Length == 0)
        {
            return [with];
        }

        foreach (Condition condition in needed)
        {
            with.Add(condition);
        }

        Condition[] zeros = [.. needed.Cast<Comparison>().Select(condition => condition with { Operator = ComparisonOperator.Equal })];
        PlanBlock without = new(_tables, _conditions, _variables, Branch);
        without.Add(zeros is [Condition only] ? only : new AnyOf(zeros));
        return [with, without];
    }

    // Each BIND can use the one before it twice, so fifty of them could make a text or a query that fills the memory.
    private static void ThrowIfTooLarge(Assignment assignment, BoundTerm value)
    {
        const int LongestText = 100_000;
        const int MostParts = 1_000;
        bool isTooLarge = value.Shape is FixedShape { Term: Literal literal }
            ? literal.Text.Length > LongestText
            : value.Values.Sum(CountParts) > MostParts;
        if (isTooLarge)
        {
            throw new QuestionException($"The value that BIND gives ?{assignment.Variable} is too large.");
        }
    }

    private static int CountParts(Operand operand) => operand switch
    {
        ArithmeticOperand arithmetic => 1 + CountParts(arithmetic.Left) + CountParts(arithmetic.Right),
        JoinedTextOperand joined => 1 + joined.Parts.Sum(CountParts),
        LetterCaseOperand letters => 1 + CountParts(letters.Text),
        _ => 1,
    };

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

        return Give(((Variable)wanted).Name, found);
    }

    private bool Give(string name, BoundTerm value) =>
        _variables.TryAdd(name, value) || RequireSame(_variables[name], value);

    private bool RequireSame(BoundTerm first, BoundTerm second) =>
        TermComparison.CanBeSame(first, second) && Require(TermComparison.Compare(first, ComparisonOperator.Equal, second));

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
