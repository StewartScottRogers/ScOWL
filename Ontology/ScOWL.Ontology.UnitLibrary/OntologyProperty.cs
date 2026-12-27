namespace ScOWL.Ontology;

/// <summary>Something said about a thing: a value, such as a name, or a link to another thing.</summary>
/// <param name="Iri">Its IRI.</param>
/// <param name="Label">Its name for people.</param>
/// <param name="Comment">What it means, or null when no file says.</param>
/// <param name="Parents">The IRIs of the properties that it is a more exact form of.</param>
/// <param name="Domains">The IRIs of the classes that have it.</param>
/// <param name="Ranges">The IRIs of the classes or datatypes of its values.</param>
public sealed record OntologyProperty(
    string Iri,
    string Label,
    string? Comment,
    IReadOnlyList<string> Parents,
    IReadOnlyList<string> Domains,
    IReadOnlyList<string> Ranges);
