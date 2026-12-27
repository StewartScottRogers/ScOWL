using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sql;

/// <summary>One side of a comparison.</summary>
/// <param name="Sql">The side, already written as SQL.</param>
/// <param name="Column">The column that it is, or that it is the smallest or largest value of. Null for anything else.</param>
/// <param name="Value">The value that is sent beside the SQL, or null when this is not one.</param>
public sealed record ComparedSide(string Sql, (TableName Table, string Column)? Column, object? Value);
