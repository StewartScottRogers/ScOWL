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
    internal static readonly AllOf Always = new([]);
    internal static readonly AnyOf Never = new([]);

    internal static readonly Truth Error = new(Never, Never) { CanBeError = true };

    /// <summary>Gets whether it is an error in some rows, or may be.</summary>
    internal bool CanBeError { get; init; }

    internal static Truth Of(bool isTrue) => isTrue ? new Truth(Always, Never) : new Truth(Never, Always);

    internal static Truth And(IReadOnlyList<Truth> parts) =>
        new(All(parts.Select(part => part.Holds)), Any(parts.Select(part => part.Fails))) { CanBeError = parts.Any(part => part.CanBeError) };

    internal static Truth Or(IReadOnlyList<Truth> parts) =>
        new(Any(parts.Select(part => part.Holds)), All(parts.Select(part => part.Fails))) { CanBeError = parts.Any(part => part.CanBeError) };

    internal static bool IsNever(Condition condition) => condition is AnyOf { Conditions.Count: 0 };

    internal static bool IsAlways(Condition condition) => condition is AllOf { Conditions.Count: 0 };

    /// <summary>Joins truths of which each counts only where its own condition holds. No two of those hold in one row.</summary>
    internal static Truth Join(IReadOnlyList<(Condition When, Truth Truth)> parts, bool canBeError) =>
        new(Any(parts.Select(part => All([part.When, part.Truth.Holds]))), Any(parts.Select(part => All([part.When, part.Truth.Fails]))))
        {
            CanBeError = canBeError || parts.Any(part => part.Truth.CanBeError),
        };

    internal Truth Opposite() => new(Fails, Holds) { CanBeError = CanBeError };

    /// <summary>Finds when it is an error.</summary>
    internal Condition Errs() => CanBeError ? OppositeOf(Any([Holds, Fails])) : Never;

    /// <summary>
    /// Makes the condition that holds in every other row. No condition here is NULL in a row that counts: what has a
    /// division in it stands beside the condition that the divisor is not zero.
    /// </summary>
    internal static Condition OppositeOf(Condition condition) => condition switch
    {
        Comparison comparison => comparison with { Operator = TermComparison.OppositeOf(comparison.Operator) },
        Not not => not.Condition,
        _ when IsAlways(condition) => Never,
        _ when IsNever(condition) => Always,
        _ => new Not(condition),
    };

    // An empty AllOf always holds and an empty AnyOf never does. Neither of them is left inside another condition.
    internal static Condition All(IEnumerable<Condition> conditions)
    {
        Condition[] parts = [.. conditions.SelectMany(condition => condition is AllOf inner ? inner.Conditions : [condition]).Distinct()];
        return parts switch
        {
            _ when parts.Any(IsNever) || parts.Any(part => parts.Contains(OppositeOf(part))) => Never,
            [Condition only] => only,
            _ => new AllOf(parts),
        };
    }

    internal static Condition Any(IEnumerable<Condition> conditions)
    {
        Condition[] parts = [.. conditions.SelectMany(condition => condition is AnyOf inner ? inner.Conditions : [condition]).Distinct()];
        return parts switch
        {
            _ when parts.Any(IsAlways) => Always,
            [Condition only] => only,
            _ => new AnyOf(parts),
        };
    }
}
