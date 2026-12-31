using ScOWL.Databases.Abstractions;

namespace ScOWL.Query;

/// <summary>Finds what is allowed in a question but is often a mistake, such as a misspelled variable.</summary>
public static class QuestionReview
{
    /// <summary>Looks through a question.</summary>
    /// <param name="question">The question.</param>
    /// <returns>A sentence for each doubt.</returns>
    public static IReadOnlyList<string> FindDoubts(Question question)
    {
        ArgumentNullException.ThrowIfNull(question);
        IEnumerable<string> lonely = Mentions(question)
            .CountBy(name => name)
            .Where(mention => mention.Value == 1 && !question.Variables.Contains(mention.Key))
            .Select(mention => $"?{mention.Key} is mentioned only once, so nothing else in the question depends on it. Is it misspelled?");
        return [.. FindIdleMinus(question.Where), .. lonely];
    }

    // By SPARQL's rules, MINUS takes away only matches with which it shares a variable.
    private static IEnumerable<string> FindIdleMinus(Group group)
    {
        for (int index = 0; index < group.Elements.Count; index++)
        {
            if (group.Elements[index] is Minus minus)
            {
                string[] before = [.. group.Elements.Take(index).SelectMany(element => element.Variables()).Distinct()];
                IReadOnlyList<string> inside = minus.Group.Variables();
                if (!before.Intersect(inside).Any())
                {
                    yield return $"MINUS shares no variable with what stands before it, so it takes nothing away. Inside it: {Join(inside)}. Before it: {Join(before)}.";
                }
            }
        }

        foreach (string doubt in GroupsIn(group).SelectMany(FindIdleMinus))
        {
            yield return doubt;
        }
    }

    private static string Join(IReadOnlyList<string> names) => names.Count == 0 ? "none" : string.Join(", ", names.Select(name => $"?{name}"));

    private static IEnumerable<Group> GroupsIn(Group group) => group.Elements
        .SelectMany(element => element switch
        {
            Optional optional => [optional.Group],
            Alternatives alternatives => alternatives.Branches,
            Minus minus => [minus.Group],
            _ => Enumerable.Empty<Group>(),
        })
        .Concat(group.Filters.OfType<NotExists>().Select(filter => filter.Group));

    private static IEnumerable<string> Mentions(Question question) =>
    [
        .. Mentions(question.Where),
        .. question.GroupBy,
        .. question.Order.Select(order => order.Variable),
        .. question.Calculations.Select(calculation => calculation.Variable).OfType<string>(),
        .. question.GroupFilters.Select(filter => filter.Calculation.Variable).OfType<string>(),
    ];

    private static IEnumerable<string> Mentions(Group group) =>
    [
        .. group.Elements.SelectMany(element => element switch
        {
            Assignment assignment => [assignment.Variable, .. Mentions(assignment.Value)],
            Pattern or ValueList => element.Variables(),
            _ => [],
        }),
        .. group.Filters.OfType<Filter>().SelectMany(filter => Mentions(filter.Expression)),
        .. GroupsIn(group).SelectMany(Mentions),
    ];

    private static IEnumerable<string> Mentions(Expression expression) => expression switch
    {
        TermExpression { Term: Variable variable } => [variable.Name],
        TermExpression => [],
        ComparisonExpression comparison => [.. Mentions(comparison.Left), .. Mentions(comparison.Right)],
        ArithmeticExpression arithmetic => [.. Mentions(arithmetic.Left), .. Mentions(arithmetic.Right)],
        AndExpression all => all.Parts.SelectMany(Mentions),
        OrExpression any => MentionsOfAny(any.Parts),
        NotExpression not => Mentions(not.Part),
        FunctionExpression function => function.Arguments.SelectMany(Mentions),
        _ => throw new NotSupportedException($"Unknown expression {expression.GetType().Name}."),
    };

    // ?a IN (1, 2) is kept as ?a = 1 || ?a = 2, with one and the same left side. It stands in the question only once.
    private static IEnumerable<string> MentionsOfAny(IReadOnlyList<Expression> parts)
    {
        Expression? shared = (parts[0] as ComparisonExpression)?.Left;
        bool isList = shared is not null && parts.All(part => part is ComparisonExpression comparison && ReferenceEquals(comparison.Left, shared));
        return isList
            ? [.. Mentions(shared!), .. parts.SelectMany(part => Mentions(((ComparisonExpression)part).Right))]
            : parts.SelectMany(Mentions);
    }
}
