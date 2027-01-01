using ScOWL.Databases.Abstractions;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>A question in the ontology's terms.</summary>
/// <param name="Variables">The names to answer with, in order: variables and calculations.</param>
/// <param name="Calculations">The calculations among those names.</param>
/// <param name="GroupBy">The variables whose equal values make one group for the calculations.</param>
/// <param name="IsDistinct">Whether equal answers are given once.</param>
/// <param name="Where">What must be true.</param>
/// <param name="GroupFilters">The comparisons that must hold for a group of matches.</param>
/// <param name="Order">What to sort by, the most important first.</param>
/// <param name="Offset">How many answers to skip.</param>
/// <param name="Limit">The most answers to give, or null for all of them.</param>
public sealed record Question(
    IReadOnlyList<string> Variables,
    IReadOnlyList<Calculation> Calculations,
    IReadOnlyList<string> GroupBy,
    bool IsDistinct,
    Group Where,
    IReadOnlyList<GroupFilter> GroupFilters,
    IReadOnlyList<VariableOrder> Order,
    long Offset,
    long? Limit)
{
    /// <summary>Gets a value indicating whether each answer stands for a group instead of for one match.</summary>
    public bool IsGrouped => Calculations.Count > 0 || GroupBy.Count > 0;
}

/// <summary>A calculation over a group, such as <c>(SUM(?total) AS ?revenue)</c>.</summary>
/// <param name="Name">The name of its result.</param>
/// <param name="Function">The calculation.</param>
/// <param name="Variable">What it is over, or null for <c>COUNT(*)</c>.</param>
/// <param name="IsDistinct">Whether equal values count once.</param>
public sealed record Calculation(string Name, AggregateFunction Function, string? Variable, bool IsDistinct);

/// <summary>A comparison for groups, after HAVING.</summary>
/// <param name="Calculation">The calculation. Its name is empty when it stands only here.</param>
/// <param name="Operator">How the two compare.</param>
/// <param name="Value">The value to compare with.</param>
public sealed record GroupFilter(Calculation Calculation, ComparisonOperator Operator, Literal Value);

/// <summary>What stands between two braces.</summary>
/// <param name="Elements">The parts, in the order they stand.</param>
/// <param name="Filters">What must hold for every match of the parts.</param>
public sealed record Group(IReadOnlyList<GroupElement> Elements, IReadOnlyList<MatchCondition> Filters)
{
    /// <summary>Lists the variables that a match can give a value, in the order they stand.</summary>
    /// <returns>Their names, once each.</returns>
    public IReadOnlyList<string> Variables() => [.. Elements.SelectMany(element => element.Variables()).Distinct()];

    // The groups that the filters look for, by EXISTS and NOT EXISTS, and whether each stands after a NOT. An EXISTS
    // anywhere but by itself or under !, && and || is refused, so it needs no looking for.
    internal IEnumerable<(Group Group, bool IsNegated)> TestedGroups() => Filters.SelectMany(filter => filter switch
    {
        NotExists absent => [(absent.Group, true)],
        Filter condition => TestedGroups(condition.Expression, isNegated: false),
        _ => [],
    });

    private static IEnumerable<(Group Group, bool IsNegated)> TestedGroups(Expression expression, bool isNegated) => expression switch
    {
        ExistsExpression exists => [(exists.Group, isNegated)],
        NotExpression not => TestedGroups(not.Part, !isNegated),
        AndExpression all => all.Parts.SelectMany(part => TestedGroups(part, isNegated)),
        OrExpression any => any.Parts.SelectMany(part => TestedGroups(part, isNegated)),
        _ => [],
    };
}

/// <summary>A part of a group.</summary>
public abstract record GroupElement
{
    /// <summary>Lists the variables that a match can give a value.</summary>
    /// <returns>Their names.</returns>
    public abstract IEnumerable<string> Variables();
}

/// <summary>
/// A SELECT inside braces. It is answered by itself, and only what it selects is seen outside it.
/// </summary>
/// <param name="Question">The inner question.</param>
public sealed record SubSelect(Question Question) : GroupElement
{
    /// <inheritdoc/>
    public override IEnumerable<string> Variables() => Question.Variables;
}

/// <summary>A group that adds to a match where it fits, and otherwise leaves the match as it is.</summary>
/// <param name="Group">The group.</param>
public sealed record Optional(Group Group) : GroupElement
{
    /// <inheritdoc/>
    public override IEnumerable<string> Variables() => Group.Variables();
}

/// <summary>Groups of which any can match.</summary>
/// <param name="Branches">The groups.</param>
public sealed record Alternatives(IReadOnlyList<Group> Branches) : GroupElement
{
    /// <inheritdoc/>
    public override IEnumerable<string> Variables() => Branches.SelectMany(branch => branch.Variables());
}

/// <summary>A new variable with a value worked out from what stands before it in the group.</summary>
/// <param name="Variable">Its name.</param>
/// <param name="Value">The value. Where it is an error, the variable has no value.</param>
public sealed record Assignment(string Variable, Expression Value) : GroupElement
{
    /// <inheritdoc/>
    public override IEnumerable<string> Variables() => [Variable];
}

/// <summary>
/// A group whose matches take away the matches before it that they agree with. Unlike <see cref="NotExists"/>, it is
/// answered by itself, and takes nothing away from a match with which it shares no variable.
/// </summary>
/// <param name="Group">The group.</param>
public sealed record Minus(Group Group) : GroupElement
{
    /// <inheritdoc/>
    public override IEnumerable<string> Variables() => [];
}

/// <summary>A list of values that the question brings itself. A match must agree with one of its rows, and counts once for each.</summary>
/// <param name="Names">The variables that get the values, once each.</param>
/// <param name="Rows">The values, in the order of the variables. Null stands for UNDEF, which leaves the variable as it is.</param>
public sealed record ValueList(IReadOnlyList<string> Names, IReadOnlyList<IReadOnlyList<RdfTerm?>> Rows) : GroupElement
{
    /// <inheritdoc/>
    public override IEnumerable<string> Variables() => Names;

    /// <summary>Lists the variables that every row gives a value.</summary>
    /// <returns>Their names.</returns>
    public IEnumerable<string> CertainVariables() => Names.Where((_, place) => Rows.All(row => row[place] is not null));
}

/// <summary>Something that must hold for every match of a group.</summary>
public abstract record MatchCondition;

/// <summary>A group that must not match.</summary>
/// <param name="Group">The group.</param>
public sealed record NotExists(Group Group) : MatchCondition;

/// <summary>A statement with variables in it.</summary>
/// <param name="Subject">What it is about.</param>
/// <param name="Predicate">The property's IRI.</param>
/// <param name="Object">The value.</param>
public sealed record Pattern(QuestionTerm Subject, string Predicate, QuestionTerm Object) : GroupElement
{
    /// <inheritdoc/>
    public override IEnumerable<string> Variables() => new[] { Subject, Object }.OfType<Variable>().Select(variable => variable.Name);
}

/// <summary>An expression that must hold. Where it is an error, it does not.</summary>
/// <param name="Expression">The expression.</param>
public sealed record Filter(Expression Expression) : MatchCondition;

/// <summary>A variable to sort by.</summary>
/// <param name="Variable">Its name.</param>
/// <param name="IsDescending">Whether the largest comes first.</param>
public sealed record VariableOrder(string Variable, bool IsDescending);

/// <summary>A variable or a fixed term.</summary>
public abstract record QuestionTerm;

/// <summary>Something to find.</summary>
/// <param name="Name">Its name, without the question mark.</param>
public sealed record Variable(string Name) : QuestionTerm;

/// <summary>Something already known.</summary>
/// <param name="Term">The IRI or literal.</param>
public sealed record Known(RdfTerm Term) : QuestionTerm;
