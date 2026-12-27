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
                    new GroupScope(Union(Outer, possible), possible.ToHashSet(), Fixed).Visit(optional.Group);
                    break;
                case Alternatives alternatives:
                    GroupScope inner = new(Union(Outer, possible), None, Fixed);
                    HashSet<string>[] branches = alternatives.Branches.Select(inner.Visit).ToArray();
                    certain.UnionWith(branches.Aggregate((first, second) => [.. first.Intersect(second)]));
                    break;
                default:
                    certain.UnionWith(element.Variables());
                    break;
            }

            possible.UnionWith(element.Variables());
        }

        HashSet<string> visible = Union(Union(possible, ForFilters), Fixed);
        foreach (string name in group.Filters.OfType<Filter>().SelectMany(filter => filter.Variables()))
        {
            ThrowIfNotVisible(name, visible);
        }

        foreach (NotExists filter in group.Filters.OfType<NotExists>())
        {
            ThrowIfHidden(filter.Group, visible);
            new GroupScope(None, None, visible).Visit(filter.Group);
        }

        return certain;
    }

    private static HashSet<string> Union(IEnumerable<string> first, IEnumerable<string> second) => [.. first, .. second];

    private void ThrowIfHidden(Group group, HashSet<string> alreadyHere)
    {
        string? hidden = group.Variables().FirstOrDefault(name => Outer.Contains(name) && !alreadyHere.Contains(name));
        if (hidden is not null)
        {
            throw new QuestionException($"?{hidden} is used in an inner group and outside it, but not in the group between them. Mention it there too, or move the inner group out.");
        }
    }

    private void ThrowIfNotVisible(string name, HashSet<string> visible)
    {
        if (visible.Contains(name))
        {
            return;
        }

        throw new QuestionException(Outer.Contains(name)
            ? $"The FILTER on ?{name} stands in a group that does not mention it. Move the FILTER to the group that does."
            : $"No statement in the question mentions ?{name}.");
    }
}
