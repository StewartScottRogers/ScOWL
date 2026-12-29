using ScOWL.Databases.Abstractions;

namespace ScOWL.Query;

/// <summary>
/// What an expression gives in some of a block's rows. The cases of one expression share no row, and together they have
/// all of them.
/// </summary>
/// <param name="When">What is true of those rows, and of no others.</param>
/// <param name="Value">The value, or null when it is an error or there is none.</param>
internal sealed record Case(Condition When, BoundTerm? Value);
