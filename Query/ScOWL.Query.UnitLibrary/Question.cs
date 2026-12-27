using ScOWL.Databases.Abstractions;
using ScOWL.Rdf;

namespace ScOWL.Query;

/// <summary>A question in the ontology's terms.</summary>
/// <param name="Variables">The names of the variables to answer with, in order.</param>
/// <param name="IsDistinct">Whether equal answers are given once.</param>
/// <param name="Patterns">The statements that must all be true.</param>
/// <param name="Filters">The comparisons that must all hold.</param>
/// <param name="Order">What to sort by, the most important first.</param>
/// <param name="Offset">How many answers to skip.</param>
/// <param name="Limit">The most answers to give, or null for all of them.</param>
public sealed record Question(
    IReadOnlyList<string> Variables,
    bool IsDistinct,
    IReadOnlyList<Pattern> Patterns,
    IReadOnlyList<Filter> Filters,
    IReadOnlyList<VariableOrder> Order,
    long Offset,
    long? Limit);

/// <summary>A statement with variables in it.</summary>
/// <param name="Subject">What it is about.</param>
/// <param name="Predicate">The property's IRI.</param>
/// <param name="Object">The value.</param>
public sealed record Pattern(QuestionTerm Subject, string Predicate, QuestionTerm Object);

/// <summary>A comparison.</summary>
/// <param name="Left">The left side.</param>
/// <param name="Operator">How the sides compare.</param>
/// <param name="Right">The right side.</param>
public sealed record Filter(QuestionTerm Left, ComparisonOperator Operator, QuestionTerm Right);

/// <summary>A variable to sort by.</summary>
/// <param name="Variable">Its name.</param>
/// <param name="IsDescending">Whether the largest comes first.</param>
public sealed record VariableOrder(string Variable, bool IsDescending);

/// <summary>A variable or a fixed term.</summary>
public abstract record QuestionTerm;

/// <summary>Something to find.</summary>
/// <param name="Name">Its name, without the question mark.</param>
public sealed record Variable(string Name) : QuestionTerm;

/// <summary>Something already known.</summary>
/// <param name="Term">The IRI or literal.</param>
public sealed record Known(RdfTerm Term) : QuestionTerm;
