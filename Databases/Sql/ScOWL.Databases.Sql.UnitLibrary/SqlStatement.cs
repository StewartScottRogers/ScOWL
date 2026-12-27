namespace ScOWL.Databases.Sql;

/// <summary>A SELECT, and the values for the question marks in it.</summary>
/// <param name="Text">The SQL.</param>
/// <param name="Parameters">The values, in order.</param>
public sealed record SqlStatement(string Text, IReadOnlyList<object> Parameters);
