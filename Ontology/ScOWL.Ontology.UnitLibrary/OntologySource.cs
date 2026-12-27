namespace ScOWL.Ontology;

/// <summary>One of the text files that together describe an ontology.</summary>
/// <param name="Name">The file's name. Its ending chooses the reader.</param>
/// <param name="BaseIri">The IRI that the file's relative IRIs start from.</param>
/// <param name="Open">Opens the text.</param>
public sealed record OntologySource(string Name, string BaseIri, Func<TextReader> Open);
