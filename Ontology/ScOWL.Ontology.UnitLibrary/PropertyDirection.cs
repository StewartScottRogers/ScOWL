namespace ScOWL.Ontology;

/// <summary>A property, and whether its statements are read backwards, from the value to the thing that has it.</summary>
/// <param name="Iri">The property.</param>
/// <param name="IsInverted">Whether they are read backwards.</param>
public sealed record PropertyDirection(string Iri, bool IsInverted);
