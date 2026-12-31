namespace ScOWL.Databases.Abstractions;

/// <summary>What a session sends to its database for a query.</summary>
/// <param name="Text">The SQL. It never has a value from the question in it.</param>
/// <param name="Values">The values that are sent beside it, in the order of their places.</param>
public sealed record DatabaseStatement(string Text, IReadOnlyList<object> Values);
