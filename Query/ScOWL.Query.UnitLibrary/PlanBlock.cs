using System.Globalization;
using ScOWL.Databases.Abstractions;
using ScOWL.Mapping;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>What a variable is in one block: a shape, and the columns that fill it.</summary>
internal sealed record BoundTerm(TermShape Shape, IReadOnlyList<ColumnReference> Columns);

/// <summary>
/// One way to make every pattern true, while the planner builds it. Adding to a block makes a new one,
/// and gives null when the result could never hold a row.
/// </summary>
internal sealed class PlanBlock
{
    internal static readonly PlanBlock Empty = new([], [], new Dictionary<string, BoundTerm>(), string.Empty);

    private static readonly string[] NumericDatatypes = [Vocabulary.XsdInteger, Vocabulary.XsdDecimal, Vocabulary.XsdDouble];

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

    internal static bool IsNumeric(string? datatype) => NumericDatatypes.Contains(datatype);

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

    /// <summary>Makes a comparison hold.</summary>
    internal PlanBlock? With(Filter filter)
    {
        PlanBlock next = new(_tables, _conditions, _variables, Branch);
        bool isPossible = (filter.Left, filter.Right) switch
        {
            // A comparison with a variable that has no value never holds.
            (Variable left, Variable right) => Find(left.Name) is BoundTerm first && Find(right.Name) is BoundTerm second && next.Compare(first, filter.Operator, second),
            (Variable left, Known right) => Find(left.Name) is BoundTerm term && next.Compare(term, filter.Operator, right.Term),
            (Known left, Variable right) => Find(right.Name) is BoundTerm term && next.Compare(term, Mirror(filter.Operator), left.Term),
            _ => throw new QuestionException("A FILTER must compare at least one variable."),
        };
        return isPossible ? next : null;
    }

    private static BoundTerm IriOf(IriTemplate template, string row) =>
        new(new IriShape(template), [.. template.Columns.Select(column => new ColumnReference(row, column))]);

    private static ComparisonOperator Mirror(ComparisonOperator comparison) => comparison switch
    {
        ComparisonOperator.Less => ComparisonOperator.Greater,
        ComparisonOperator.LessOrEqual => ComparisonOperator.GreaterOrEqual,
        ComparisonOperator.Greater => ComparisonOperator.Less,
        ComparisonOperator.GreaterOrEqual => ComparisonOperator.LessOrEqual,
        _ => comparison,
    };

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
                return new BoundTerm(new LiteralShape(column.Datatype, column.Language), [new ColumnReference(row, column.Column)]);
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
        foreach (ColumnReference column in found.Columns)
        {
            Add(new HasValue(column));
        }

        if (wanted is Known known)
        {
            return Compare(found, ComparisonOperator.Equal, known.Term);
        }

        string name = ((Variable)wanted).Name;
        return _variables.TryAdd(name, found) || Compare(_variables[name], ComparisonOperator.Equal, found);
    }

    private bool Compare(BoundTerm left, ComparisonOperator comparison, BoundTerm right)
    {
        if (left.Shape is LiteralShape leftLiteral && right.Shape is LiteralShape rightLiteral)
        {
            if (!AreComparable(leftLiteral, rightLiteral.Datatype, rightLiteral.Language))
            {
                return false;
            }

            Add(new Comparison(new ColumnOperand(left.Columns[0]), comparison, new ColumnOperand(right.Columns[0])));
            return true;
        }

        if (comparison is not (ComparisonOperator.Equal or ComparisonOperator.NotEqual))
        {
            return false;
        }

        bool isEqualWanted = comparison == ComparisonOperator.Equal;
        if (left.Shape is not IriShape leftIri || right.Shape is not IriShape rightIri || leftIri.Template.NeverMeets(rightIri.Template))
        {
            return !isEqualWanted;
        }

        if (!isEqualWanted || !leftIri.Template.HasSameShapeAs(rightIri.Template))
        {
            throw new QuestionException($"ScOWL cannot compare things made by the templates '{leftIri.Template}' and '{rightIri.Template}' in this way yet.");
        }

        foreach ((ColumnReference first, ColumnReference second) in left.Columns.Zip(right.Columns))
        {
            AddEqual(first, second);
        }

        return true;
    }

    private bool Compare(BoundTerm left, ComparisonOperator comparison, RdfTerm right)
    {
        bool isEqualWanted = comparison == ComparisonOperator.Equal;
        bool isDifferenceWanted = comparison == ComparisonOperator.NotEqual;
        switch (left.Shape, right)
        {
            case (LiteralShape shape, Literal literal):
                if (!AreComparable(shape, literal.Datatype, literal.Language))
                {
                    return false;
                }

                Add(new Comparison(new ColumnOperand(left.Columns[0]), comparison, new ValueOperand(ToDatabaseValue(literal))));
                return true;
            case (IriShape shape, Iri iri) when isEqualWanted || isDifferenceWanted:
                IReadOnlyList<string>? values = shape.Template.Match(iri.Value);
                if (values is null)
                {
                    return isDifferenceWanted;
                }

                if (isDifferenceWanted && values.Count > 1)
                {
                    throw new QuestionException($"ScOWL does not support != with things made by the template '{shape.Template}' yet.");
                }

                foreach ((ColumnReference column, string value) in left.Columns.Zip(values))
                {
                    Add(new Comparison(new ColumnOperand(column), comparison, new ValueOperand(value)));
                }

                return true;
            default:
                return isDifferenceWanted;
        }
    }

    // A column without a datatype or language in the mapping can hold anything, so let the database compare.
    internal static bool AreComparable(LiteralShape shape, string? datatype, string? language)
    {
        if (shape.Language != language)
        {
            return false;
        }

        bool isEitherOpen = shape.Datatype is null || datatype is null;
        bool areBothNumbers = IsNumeric(shape.Datatype) && IsNumeric(datatype);
        return language is not null || isEitherOpen || areBothNumbers || shape.Datatype == datatype;
    }

    internal static object ToDatabaseValue(Literal literal)
    {
        const NumberStyles Style = NumberStyles.Float;
        CultureInfo culture = CultureInfo.InvariantCulture;
        return literal.Datatype switch
        {
            Vocabulary.XsdInteger when long.TryParse(literal.Text, Style, culture, out long whole) => whole,
            Vocabulary.XsdInteger or Vocabulary.XsdDecimal when decimal.TryParse(literal.Text, Style, culture, out decimal exact) => exact,
            Vocabulary.XsdDouble when double.TryParse(literal.Text, Style, culture, out double real) => real,
            Vocabulary.XsdInteger or Vocabulary.XsdDecimal or Vocabulary.XsdDouble => throw new QuestionException($"{literal} is not a number that ScOWL can use."),
            Vocabulary.XsdBoolean => literal.Text is "true" or "1",
            _ => literal.Text,
        };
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
