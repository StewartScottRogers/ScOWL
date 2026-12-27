namespace ScOWL.Rdf;

/// <summary>One statement: a subject, what is said about it, and the value.</summary>
/// <param name="Subject">What the statement is about.</param>
/// <param name="Predicate">What is said.</param>
/// <param name="Object">The value.</param>
/// <param name="Line">The line of the file where it stands, counted from 1.</param>
public sealed record Triple(RdfTerm Subject, Iri Predicate, RdfTerm Object, int Line);
