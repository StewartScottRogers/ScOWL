using ScOWL.Databases.Abstractions;

namespace ScOWL.Databases.Sql;

/// <summary>One side of a comparison.</summary>
/// <param name="Sql">The side, already written as SQL.</param>
/// <param name="Column">The column that it is, or that it is the smallest or largest value of. Null for anything else.</param>
/// <param name="Value">The value that is sent beside the SQL, or null when this is not one.</param>
/// <param name="IsMadeText">Whether it is a text that the question makes.</param>
/// <param name="IsOutput">Whether it is made of a slot, as the dialect wrote it for the answer.</param>
/// <param name="IsMoment">Whether the ontology or the question says that it is a date with a time, even when it is kept as a text.</param>
public sealed record ComparedSide(string Sql, (TableName Table, string Column)? Column, object? Value, bool IsMadeText = false, bool IsOutput = false, bool IsMoment = false);
