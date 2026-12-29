namespace ScOWL.Query;

/// <summary>
/// Checks which variables each part of a question can see. SPARQL answers inner groups first, by themselves. The planner
/// works from the outside in, which gives the same answers except in rare questions. Those are refused here.
/// </summary>
/// <param name="Outer">The variables that groups around this one have before it.</param>
/// <param name="ForFilters">The variables of the group just outside that filters here can use.</param>
/// <param name="Fixed">The variables that already have one value here, because the group stands in NOT EXISTS.</param>
internal sealed record GroupScope(IReadOnlySet<string> Outer, IReadOnlySet<string> ForFilters, IReadOnlySet<string> Fixed)
{
    private static readonly IReadOnlySet<string> None = new HashSet<string>();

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
                    new GroupScope(Union(Outer, possible), possible.ToHashSet(), Fixed) { Hidden = Hidden }.Visit(optional.Group);
                    break;
                case Minus minus:
                    ThrowIfMinusIsWrong(minus.Group, possible, certain);
                    new GroupScope(None, None, None) { Hidden = Union(Union(Outer, possible), Hidden) }.Visit(minus.Group);
                    break;
                case Alternatives alternatives:
                    GroupScope inner = new(Union(Outer, possible), None, Fixed) { Hidden = Hidden };
                    HashSet<string>[] branches = alternatives.Branches.Select(inner.Visit).ToArray();
                    certain.UnionWith(branches.Aggregate((first, second) => [.. first.Intersect(second)]));
                    break;
                case ValueList values:
                    certain.UnionWith(values.CertainVariables());
                    break;
                case Assignment assignment:
                    ThrowIfAssignmentIsWrong(assignment, possible, certain);
                    break;
                default:
                    certain.UnionWith(element.Variables());
                    break;
            }

            possible.UnionWith(element.Variables());
        }

        HashSet<string> visible = Union(Union(possible, ForFilters), Fixed);
        foreach (string name in group.Filters.OfType<Filter>().SelectMany(filter => filter.Expression.Variables()))
        {
            ThrowIfNotVisible(name, visible);
            if (!ForFilters.Contains(name))
            {
                ThrowIfUncertainHere(name, certain);
            }
        }

        foreach (NotExists filter in group.Filters.OfType<NotExists>())
        {
            ThrowIfHidden(filter.Group, visible);
            new GroupScope(None, None, visible) { Hidden = Hidden }.Visit(filter.Group);
        }

        return certain;
    }

    private void ThrowIfMinusIsWrong(Group group, HashSet<string> before, HashSet<string> certain)
    {
        string? replaced = MentionedIn(group).FirstOrDefault(Fixed.Contains);
        if (replaced is not null)
        {
            throw new QuestionException($"MINUS inside NOT EXISTS cannot use ?{replaced} from outside the NOT EXISTS: by the SPARQL standard it would leave nothing out. Use NOT EXISTS instead of the MINUS.");
        }

        foreach (string name in group.Variables().Where(before.Contains))
        {
            ThrowIfUncertainHere(name, certain);
        }
    }

    // Every variable, also those that cannot get a value from the group.
    private static IEnumerable<string> MentionedIn(Group group) => group.Elements
        .SelectMany(element => element switch
        {
            Optional optional => MentionedIn(optional.Group),
            Minus minus => MentionedIn(minus.Group),
            Alternatives alternatives => alternatives.Branches.SelectMany(MentionedIn),
            Assignment assignment => assignment.Value.Variables().Append(assignment.Variable),
            _ => element.Variables(),
        })
        .Concat(group.Filters.SelectMany(filter => filter switch
        {
            NotExists absent => MentionedIn(absent.Group),
            Filter expression => expression.Expression.Variables(),
            _ => [],
        }));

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
        if (before.Contains(target) || Outer.Contains(target) || Fixed.Contains(target))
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
