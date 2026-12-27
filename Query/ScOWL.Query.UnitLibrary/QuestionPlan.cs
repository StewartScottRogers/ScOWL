using ScOWL.Databases.Abstractions;

namespace ScOWL.Query;

/// <summary>How to answer a question.</summary>
/// <param name="Query">What to ask the database, or null when it is already certain that there is no answer.</param>
/// <param name="Variables">How to read each variable of the answer from a row.</param>
public sealed record QuestionPlan(RelationalQuery? Query, IReadOnlyList<AnswerVariable> Variables);

/// <summary>A variable of the answer.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Sources">The places in a row where its value can be. In any one row, exactly one of them is filled.</param>
public sealed record AnswerVariable(string Name, IReadOnlyList<AnswerSource> Sources);

/// <summary>One place in a row where a variable's value can be.</summary>
/// <param name="Shape">How to make the term.</param>
/// <param name="FirstPosition">The position in the row of its first value.</param>
/// <param name="Count">How many values it takes.</param>
public sealed record AnswerSource(TermShape Shape, int FirstPosition, int Count);
