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
        return
        [
            .. FindIdleMinus(question.Where),
            .. FindIdleExists(question.Where, []),
            .. FindMisspelled(question),
            .. InnerQuestions(question.Where).SelectMany(FindDoubts),
        ];
    }

    private static IEnumerable<Question> InnerQuestions(Group group) => group.Elements
        .OfType<SubSelect>()
        .Select(inner => inner.Question)
        .Concat(GroupsIn(group).SelectMany(InnerQuestions));

    // A variable that a pattern mentions once is ordinary: it says that there is something. It is only suspicious beside a name that looks like it.
    private static IEnumerable<string> FindMisspelled(Question question)
    {
        string[] mentions = [.. Mentions(question)];
        string[] names = [.. mentions.Concat(question.Variables).Where(OwnNames.IsWritten).Distinct()];
        HashSet<string> withValues = [.. VariablesWithValues(question.Where)];
        foreach (string name in mentions.CountBy(name => name).Where(mention => mention.Value == 1).Select(mention => mention.Key).Except(question.Variables))
        {
            string? similar = names.FirstOrDefault(other => LooksLike(name, other));
            if (similar is not null)
            {
                yield return $"?{name} is mentioned only once, and there is also ?{similar}. Is it misspelled?";
            }
            else if (!withValues.Contains(name))
            {
                yield return $"?{name} never gets a value, because no pattern mentions it. Is it misspelled?";
            }
        }
    }

    private static IEnumerable<string> VariablesWithValues(Group group) =>
        group.Elements.SelectMany(element => element.Variables()).Concat(GroupsIn(group).SelectMany(VariablesWithValues));

    // Short names, and names with a number such as ?order1 and ?order2, look alike on purpose.
    private static bool LooksLike(string name, string other)
    {
        const int ShortestForOne = 4;
        const int ShortestForTwo = 7;
        int length = Math.Min(name.Length, other.Length);
        int most = length >= ShortestForTwo ? 2 : length >= ShortestForOne ? 1 : 0;
        bool differsOnlyInNumbers = string.Concat(name.Where(IsNoDigit)) == string.Concat(other.Where(IsNoDigit));
        return !differsOnlyInNumbers && CountDifferences(name, other) <= most;
    }

    private static bool IsNoDigit(char character) => !char.IsDigit(character);

    // How many letters to add, take out, change, or swap with the next one.
    private static int CountDifferences(string first, string second)
    {
        int[] beforePrevious = [];
        int[] previous = [.. Enumerable.Range(0, second.Length + 1)];
        for (int row = 1; row <= first.Length; row++)
        {
            int[] current = new int[second.Length + 1];
            current[0] = row;
            for (int column = 1; column <= second.Length; column++)
            {
                int changed = previous[column - 1] + (first[row - 1] == second[column - 1] ? 0 : 1);
                current[column] = Math.Min(changed, Math.Min(previous[column], current[column - 1]) + 1);
                if (row > 1 && column > 1 && first[row - 1] == second[column - 2] && first[row - 2] == second[column - 1])
                {
                    current[column] = Math.Min(current[column], beforePrevious[column - 2] + 1);
                }
            }

            (beforePrevious, previous) = (previous, current);
        }

        return previous[^1];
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

    // Without a shared variable, the answer to EXISTS or NOT EXISTS is the same for every match.
    private static IEnumerable<string> FindIdleExists(Group group, IReadOnlyList<string> outside)
    {
        string[] visible = [.. outside.Concat(group.Variables()).Distinct()];
        foreach ((Group tested, bool isNegated) in group.TestedGroups())
        {
            string[] inside = [.. Mentions(tested).Where(OwnNames.IsWritten).Distinct()];
            if (inside.Length > 0 && !visible.Intersect(inside).Any())
            {
                string word = isNegated ? "NOT EXISTS" : "EXISTS";
                yield return $"{word} shares no variable with what stands outside it, so it is true of every match or false of every match. Inside it: {Join(inside)}. Outside it: {Join(visible)}.";
            }
        }

        foreach (string doubt in GroupsIn(group).SelectMany(inner => FindIdleExists(inner, visible)))
        {
            yield return doubt;
        }
    }

    private static string Join(IReadOnlyList<string> names)
    {
        string[] written = [.. names.Where(OwnNames.IsWritten)];
        return written.Length == 0 ? "none" : string.Join(", ", written.Select(name => $"?{name}"));
    }

    private static IEnumerable<Group> GroupsIn(Group group) => group.Elements
        .SelectMany(element => element switch
        {
            Optional optional => [optional.Group],
            Alternatives alternatives => alternatives.Branches,
            Minus minus => [minus.Group],
            _ => Enumerable.Empty<Group>(),
        })
        .Concat(group.TestedGroups().Select(tested => tested.Group));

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
            Pattern or ValueList or SubSelect => element.Variables(),
            _ => [],
        }),
        .. group.Filters.OfType<Filter>().SelectMany(filter => Mentions(filter.Expression)),
        .. GroupsIn(group).SelectMany(Mentions),
    ];

    private static IEnumerable<string> Mentions(Expression expression) => expression switch
    {
        TermExpression { Term: Variable variable } => [variable.Name],
        TermExpression or ExistsExpression => [],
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
