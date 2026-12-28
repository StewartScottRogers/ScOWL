using ScOWL.Databases.Abstractions;

namespace ScOWL.Query;

/// <summary>
/// When something holds, and when it does not. SPARQL also has a third result, an error, for such things as comparing a
/// text with a number: then neither holds. An error is not the same as "does not hold", because NOT cannot make it hold.
/// </summary>
/// <param name="Holds">When it holds.</param>
/// <param name="Fails">When it does not hold.</param>
internal sealed record Truth(Condition Holds, Condition Fails)
{
    private static readonly AllOf Always = new([]);
    private static readonly AnyOf Never = new([]);

    internal static readonly Truth Error = new(Never, Never);

    internal static Truth Of(bool isTrue) => isTrue ? new Truth(Always, Never) : new Truth(Never, Always);

    internal static Truth And(IReadOnlyList<Truth> parts) =>
        new(All(parts.Select(part => part.Holds)), Any(parts.Select(part => part.Fails)));

    internal static Truth Or(IReadOnlyList<Truth> parts) =>
        new(Any(parts.Select(part => part.Holds)), All(parts.Select(part => part.Fails)));

    internal static bool IsNever(Condition condition) => condition is AnyOf { Conditions.Count: 0 };

    /// <summary>Makes it an error unless a condition holds.</summary>
    internal Truth OnlyWhere(Condition condition) => new(All([Holds, condition]), All([Fails, condition]));

    internal Truth Opposite() => new(Fails, Holds);

    // An empty AllOf always holds and an empty AnyOf never does. Neither of them is left inside another condition.
    private static Condition All(IEnumerable<Condition> conditions)
    {
        Condition[] parts = [.. conditions.SelectMany(condition => condition is AllOf inner ? inner.Conditions : [condition]).Distinct()];
        return parts switch
        {
            _ when parts.Any(IsNever) => Never,
            [Condition only] => only,
            _ => new AllOf(parts),
        };
    }

    private static Condition Any(IEnumerable<Condition> conditions)
    {
        Condition[] parts = [.. conditions.SelectMany(condition => condition is AnyOf inner ? inner.Conditions : [condition]).Distinct()];
        return parts switch
        {
            _ when parts.Any(part => part is AllOf { Conditions.Count: 0 }) => Always,
            [Condition only] => only,
            _ => new AnyOf(parts),
        };
    }
}
