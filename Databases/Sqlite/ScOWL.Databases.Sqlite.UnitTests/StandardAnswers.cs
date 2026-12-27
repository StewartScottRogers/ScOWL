using ScOWL.Databases.Abstractions;
using ScOWL.Query;
using ScOWL.Rdf;
using Match = System.Collections.Immutable.ImmutableSortedDictionary<string, ScOWL.Rdf.RdfTerm>;

namespace ScOWL.Databases.Sqlite;

/// <summary>
/// Answers questions from a list of statements, by following section 18 of the SPARQL 1.1 standard word for word:
/// inner groups first, with no thought for speed. It shares no code with the planner, so the two can check each other.
/// </summary>
internal sealed class StandardAnswers(IReadOnlyList<Triple> triples)
{
    private static readonly Match Nothing = Match.Empty;

    internal IEnumerable<Match> Answer(Group group) => Answer(group, Nothing).Where(match => group.Filters.All(filter => Holds(filter, match)));

    // Without the group's own filters, because those of an OPTIONAL group also see the match it is added to.
    private List<Match> Answer(Group group, Match @fixed)
    {
        List<Match> matches = [Nothing];
        foreach (GroupElement element in group.Elements)
        {
            matches = element switch
            {
                Pattern pattern => Join(matches, Find(pattern, @fixed)),
                Alternatives alternatives => Join(matches, [.. alternatives.Branches.SelectMany(branch => AnswerWithFilters(branch, @fixed))]),
                Optional optional => AddWhereItFits(matches, optional.Group, @fixed),
                _ => throw new NotSupportedException(),
            };
        }

        return matches;
    }

    private IEnumerable<Match> AnswerWithFilters(Group group, Match @fixed) =>
        Answer(group, @fixed).Where(match => group.Filters.All(filter => Holds(filter, match.SetItems(@fixed))));

    private List<Match> AddWhereItFits(List<Match> matches, Group group, Match @fixed)
    {
        List<Match> additions = Answer(group, @fixed);
        return matches
            .SelectMany(match =>
            {
                Match[] extended = Join([match], additions)
                    .Where(joined => group.Filters.All(filter => Holds(filter, joined.SetItems(@fixed))))
                    .ToArray();
                return extended.Length > 0 ? extended : [match];
            })
            .ToList();
    }

    private static List<Match> Join(List<Match> left, List<Match> right) =>
    [
        .. left.SelectMany(first => right
            .Where(second => second.All(pair => !first.TryGetValue(pair.Key, out RdfTerm? other) || other == pair.Value))
            .Select(second => first.SetItems(second))),
    ];

    private List<Match> Find(Pattern pattern, Match @fixed)
    {
        List<Match> found = [];
        foreach (Triple triple in triples.Where(triple => triple.Predicate.Value == pattern.Predicate))
        {
            Match? match = Fit(pattern.Subject, triple.Subject, Nothing, @fixed);
            match = match is null ? null : Fit(pattern.Object, triple.Object, match, @fixed);
            if (match is not null)
            {
                found.Add(match);
            }
        }

        return found;
    }

    private static Match? Fit(QuestionTerm wanted, RdfTerm term, Match match, Match @fixed)
    {
        RdfTerm? known = wanted switch
        {
            Known constant => constant.Term,
            Variable variable => @fixed.GetValueOrDefault(variable.Name) ?? match.GetValueOrDefault(variable.Name),
            _ => throw new NotSupportedException(),
        };
        if (known is not null)
        {
            return known == term ? match : null;
        }

        return match.SetItem(((Variable)wanted).Name, term);
    }

    private bool Holds(MatchCondition condition, Match match)
    {
        if (condition is NotExists absent)
        {
            return !AnswerWithFilters(absent.Group, match).Any();
        }

        Filter filter = (Filter)condition;
        return ValueOf(filter.Left, match) is RdfTerm left && ValueOf(filter.Right, match) is RdfTerm right && Compare(left, filter.Operator, right);
    }

    private static RdfTerm? ValueOf(QuestionTerm term, Match match) =>
        term is Known known ? known.Term : match.GetValueOrDefault(((Variable)term).Name);

    private static bool Compare(RdfTerm left, ComparisonOperator comparison, RdfTerm right)
    {
        if (left is Literal { Datatype: Vocabulary.XsdInteger } first && right is Literal { Datatype: Vocabulary.XsdInteger } second)
        {
            return Fits(long.Parse(first.Text).CompareTo(long.Parse(second.Text)), comparison);
        }

        if (left is Literal { Datatype: Vocabulary.XsdString } text && right is Literal { Datatype: Vocabulary.XsdString } otherText)
        {
            return Fits(string.CompareOrdinal(text.Text, otherText.Text), comparison);
        }

        // Two values of different kinds cannot be compared, not even to find that they differ.
        bool areBothValues = left is Literal && right is Literal;
        return !areBothValues && comparison switch
        {
            ComparisonOperator.Equal => left == right,
            ComparisonOperator.NotEqual => left != right,
            _ => false,
        };
    }

    private static bool Fits(int order, ComparisonOperator comparison) => comparison switch
    {
        ComparisonOperator.Equal => order == 0,
        ComparisonOperator.NotEqual => order != 0,
        ComparisonOperator.Less => order < 0,
        ComparisonOperator.LessOrEqual => order <= 0,
        ComparisonOperator.Greater => order > 0,
        _ => order >= 0,
    };
}
