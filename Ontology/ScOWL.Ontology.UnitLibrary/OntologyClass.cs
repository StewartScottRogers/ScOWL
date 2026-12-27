namespace ScOWL.Ontology;

/// <summary>A kind of thing, such as a customer.</summary>
/// <param name="Iri">Its IRI.</param>
/// <param name="Label">Its name for people.</param>
/// <param name="Comment">What it means, or null when no file says.</param>
/// <param name="Parents">The IRIs of the kinds that it is a kind of.</param>
public sealed record OntologyClass(string Iri, string Label, string? Comment, IReadOnlyList<string> Parents);
