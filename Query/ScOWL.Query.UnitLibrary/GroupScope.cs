namespace ScOWL.Query;

/// <summary>
/// Checks which variables each part of a question can see. SPARQL answers inner groups first, by themselves. The planner
/// works from the outside in, which gives the same answers except in rare questions. Those are refused here.
/// </summary>
/// <param name="Outer">The variables that groups around this one have before it.</param>
/// <param name="ForFilters">The variables of the group just outside that filters here can use.</param>
/// <param name="Fixed">
/// The variables that EXISTS or NOT EXISTS around the group has settled: each has a value in every match, or nothing in the test can give it one.
/// </param>
internal sealed record GroupScope(IReadOnlySet<string> Outer, IReadOnlySet<string> ForFilters, IReadOnlySet<string> Fixed)
{
    private static readonly IReadOnlySet<string> None = new HashSet<string>();

    /// <summary>Gets the variables that EXISTS or NOT EXISTS replaces by their values where they have one. MINUS cannot use them.</summary>
    private IReadOnlySet<string> Replaced { get; init; } = None;

    /// <summary>Gets those of <see cref="ForFilters"/> that have a value in every match.</summary>
    private IReadOnlySet<string> Sure { get; init; } = None;

    /// <summary>Gets the words before the innermost EXISTS or NOT EXISTS that this group stands in.</summary>
    private string Test { get; init; } = string.Empty;

    /// <summary>Gets the variables outside the MINUS that this group stands in. Nothing in the group can see them.</summary>
    private IReadOnlySet<string> Hidden { get; init; } = None;

    internal static void Check(Group group) => new GroupScope(None, None, None).Visit(group);

    /// <summary>Checks a group, and returns the variables that have a value in every match of it.</summary>
    private HashSet<string> Visit(Group group)
    {
        HashSet<string> possible = [];
        HashSet<string> certain = [];
        foreach (GroupElement element in group.Elements)
        {
            switch (element)
            {
                case Optional optional:
                    ThrowIfHidden(optional.Group, certain);

                    // A filter in the OPTIONAL sees what stands before it here. A value from further out must not take its place.
                    foreach (string name in MentionedIn(optional.Group).Where(possible.Contains))
                    {
                        ThrowIfUncertainHere(name, certain);
                    }

                    new GroupScope(Union(Outer, possible), possible.ToHashSet(), Fixed) { Hidden = Hidden, Test = Test, Replaced = Replaced, Sure = certain.ToHashSet() }.Visit(optional.Group);
                    break;
                case Minus minus:
                    ThrowIfMinusIsWrong(minus.Group, possible, certain);
                    new GroupScope(None, None, None) { Hidden = Union(Union(Outer, possible), Hidden), Test = Test }.Visit(minus.Group);
                    break;
                case Alternatives alternatives:
                    GroupScope inner = new(Union(Outer, possible), None, Fixed) { Hidden = Hidden, Test = Test, Replaced = Replaced };
                    HashSet<string>[] branches = alternatives.Branches.Select(inner.Visit).ToArray();
                    certain.UnionWith(branches.Aggregate((first, second) => [.. first.Intersect(second)]));
                    break;
                case ValueList values:
                    certain.UnionWith(values.CertainVariables());
                    break;
                case Assignment assignment:
                    ThrowIfExistsIsBuried(HasExists(assignment.Value));
                    ThrowIfAssignmentIsWrong(assignment, possible, certain);
                    break;
                default:
                    certain.UnionWith(element.Variables());
                    break;
            }

            possible.UnionWith(element.Variables());
        }

        HashSet<string> visible = Union(Union(possible, ForFilters), Fixed);
        ThrowIfExistsIsBuried(group.Filters.OfType<Filter>().Any(filter => !IsCondition(filter.Expression)));
        foreach (string name in group.Filters.OfType<Filter>().SelectMany(filter => filter.Expression.Variables()))
        {
            ThrowIfNotVisible(name, visible);
            if (!ForFilters.Contains(name))
            {
                ThrowIfUncertainHere(name, certain);
            }
        }

        foreach ((Group tested, bool isNegated) in group.TestedGroups())
        {
            ThrowIfHidden(tested, visible);

            // What has a value only outside these braces must not be replaced by it inside EXISTS.
            foreach (string name in MentionedIn(tested).Where(name => visible.Contains(name) && !ForFilters.Contains(name)))
            {
                ThrowIfUncertainHere(name, certain);
            }

            // A variable that may have no value here, and that the test itself can give one, is an ordinary variable there:
            // only the filters of its outermost braces see the value from here. Further inside, SPARQL may see none.
            HashSet<string> settled = Union(Union(certain, Sure), Fixed);
            settled.UnionWith(visible.Except(CanBeGivenIn(tested)));

            // Names that stay outside are remembered, so that a group further inside cannot take them over.
            GroupScope within = new(Outer.Except(visible).ToHashSet(), visible, settled)
            {
                Hidden = Hidden,
                Test = isNegated ? "NOT EXISTS" : "EXISTS",
                Replaced = Union(Replaced, visible),
                Sure = settled,
            };
            within.Visit(tested);
        }

        return certain;
    }

    private void ThrowIfMinusIsWrong(Group group, HashSet<string> before, HashSet<string> certain)
    {
        string? replaced = MentionedIn(group).FirstOrDefault(Replaced.Contains);
        if (replaced is not null)
        {
            throw new QuestionException($"MINUS inside {Test} cannot use ?{replaced} from outside the {Test}: by the SPARQL standard it would leave nothing out. Use NOT EXISTS instead of the MINUS.");
        }

        foreach (string name in group.Variables().Where(before.Contains))
        {
            ThrowIfUncertainHere(name, certain);
        }
    }

    // Whether EXISTS stands only where it says by itself whether the filter holds, or under !, && and ||.
    private static bool IsCondition(Expression expression) => expression switch
    {
        ExistsExpression => true,
        NotExpression not => IsCondition(not.Part),
        AndExpression all => all.Parts.All(IsCondition),
        OrExpression any => any.Parts.All(IsCondition),
        _ => !HasExists(expression),
    };

    private static bool HasExists(Expression expression) => expression switch
    {
        ExistsExpression => true,
        NotExpression not => HasExists(not.Part),
        AndExpression all => all.Parts.Any(HasExists),
        OrExpression any => any.Parts.Any(HasExists),
        ComparisonExpression comparison => HasExists(comparison.Left) || HasExists(comparison.Right),
        ArithmeticExpression arithmetic => HasExists(arithmetic.Left) || HasExists(arithmetic.Right),
        FunctionExpression function => function.Arguments.Any(HasExists),
        _ => false,
    };

    private static void ThrowIfExistsIsBuried(bool isBuried)
    {
        if (isBuried)
        {
            throw new QuestionException("ScOWL supports EXISTS and NOT EXISTS only in FILTER, by themselves or with !, && and ||. It cannot use them in BIND, SELECT, IF, COALESCE, a calculation, a comparison or a function yet.");
        }
    }

    // Every variable, also those that cannot get a value from the group.
    internal static IEnumerable<string> MentionedIn(Group group) => group.Elements
        .SelectMany(element => element switch
        {
            Optional optional => MentionedIn(optional.Group),
            Minus minus => MentionedIn(minus.Group),
            Alternatives alternatives => alternatives.Branches.SelectMany(MentionedIn),
            Assignment assignment => assignment.Value.Variables().Append(assignment.Variable),
            _ => element.Variables(),
        })
        .Concat(group.Filters.OfType<Filter>().SelectMany(filter => filter.Expression.Variables()))
        .Concat(group.TestedGroups().SelectMany(tested => MentionedIn(tested.Group)));

    // The variables that some statement, list or BIND in the group, however deep, can give a value.
    private static IEnumerable<string> CanBeGivenIn(Group group) => group.Elements
        .SelectMany(element => element switch
        {
            Optional optional => CanBeGivenIn(optional.Group),
            Minus minus => CanBeGivenIn(minus.Group),
            Alternatives alternatives => alternatives.Branches.SelectMany(CanBeGivenIn),
            _ => element.Variables(),
        })
        .Concat(group.TestedGroups().SelectMany(tested => CanBeGivenIn(tested.Group)));

    private static HashSet<string> Union(IEnumerable<string> first, IEnumerable<string> second) => [.. first, .. second];

    private void ThrowIfHidden(Group group, HashSet<string> alreadyHere)
    {
        string? hidden = group.Variables().FirstOrDefault(name => Outer.Contains(name) && !alreadyHere.Contains(name));
        if (hidden is not null)
        {
            throw new QuestionException($"?{hidden} is used in an inner group and outside it, but not in the group between them. Mention it there too, or move the inner group out.");
        }
    }

    private void ThrowIfAssignmentIsWrong(Assignment assignment, HashSet<string> before, HashSet<string> certain)
    {
        string target = assignment.Variable;
        if (before.Contains(target) || Outer.Contains(target) || Replaced.Contains(target))
        {
            throw new QuestionException($"BIND cannot give ?{target} a value, because the question already uses it before. Choose another name after AS.");
        }

        foreach (string name in assignment.Value.Variables())
        {
            if (!before.Contains(name) && !Fixed.Contains(name))
            {
                throw new QuestionException($"BIND uses ?{name}, but no statement before it in the same braces mentions ?{name}. Move the BIND below one that does.");
            }

            ThrowIfUncertainHere(name, certain);
        }
    }

    // Here the variable may have no value while it has one outside. The planner, coming from outside, would use that one.
    private void ThrowIfUncertainHere(string name, HashSet<string> certain)
    {
        if (Outer.Contains(name) && !certain.Contains(name) && !Fixed.Contains(name))
        {
            throw new QuestionException($"?{name} has a value outside these braces, but may have none inside them, where FILTER, BIND or MINUS uses it. Move that part out, or add a statement with ?{name} inside.");
        }
    }

    private void ThrowIfNotVisible(string name, HashSet<string> visible)
    {
        if (visible.Contains(name))
        {
            return;
        }

        if (Hidden.Contains(name))
        {
            throw new QuestionException($"The FILTER inside MINUS cannot see ?{name}, which stands outside its braces. Use FILTER NOT EXISTS instead of MINUS, or mention ?{name} in a statement inside too.");
        }

        throw new QuestionException(Outer.Contains(name)
            ? $"The FILTER on ?{name} stands in a group that does not mention it. Move the FILTER to the group that does."
            : $"No statement in the question mentions ?{name}.");
    }
}
