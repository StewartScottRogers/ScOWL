using ScOWL.Databases.Abstractions;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>How to answer a question.</summary>
/// <param name="Query">What to ask the database, or null when it is already certain that there is no answer.</param>
/// <param name="Variables">How to read each variable of the answer from a row.</param>
/// <param name="AlwaysHasAnAnswer">Whether there is one answer even when nothing matches, as for "how many".</param>
public sealed record QuestionPlan(RelationalQuery? Query, IReadOnlyList<AnswerVariable> Variables, bool AlwaysHasAnAnswer)
{
    /// <summary>
    /// Gets the columns that the question compares, sorts or calculates with, and that the ontology files say hold numbers.
    /// A database cannot answer rightly when one of them holds texts.
    /// </summary>
    public IReadOnlyList<(TableName Table, string Column)> NumberColumns { get; init; } = [];

    /// <summary>
    /// Gets the columns of which the question converts the texts, as <c>xsd:string</c> does. Only a database can tell
    /// whether they hold texts.
    /// </summary>
    public IReadOnlyList<(TableName Table, string Column)> TextColumns { get; init; } = [];
}

/// <summary>A variable of the answer.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Sources">The places in a row where its value can be. In any one row, at most one of them is filled.</param>
/// <param name="WhenEmpty">The value when none is filled, or null for no value.</param>
public sealed record AnswerVariable(string Name, IReadOnlyList<AnswerSource> Sources, RdfTerm? WhenEmpty = null);

/// <summary>One place in a row where a variable's value can be.</summary>
/// <param name="Shape">How to make the term.</param>
/// <param name="FirstPosition">The position in the row of its first value.</param>
/// <param name="Count">How many values it takes.</param>
public sealed record AnswerSource(TermShape Shape, int FirstPosition, int Count)
{
    /// <summary>Gets the columns that the value can come from, to name one in a message.</summary>
    public IReadOnlyList<(TableName Table, string Column)> Columns { get; init; } = [];
}
