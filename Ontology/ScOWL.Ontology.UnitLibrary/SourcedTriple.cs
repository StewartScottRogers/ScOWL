using ScOWL.Rdf;

namespace ScOWL.Ontology;

/// <summary>A statement, and the file it came from.</summary>
/// <param name="Triple">The statement.</param>
/// <param name="SourceName">The file.</param>
public sealed record SourcedTriple(Triple Triple, string SourceName)
{
    /// <summary>Gets the place of the statement, such as <c>sales.ttl line 12</c>.</summary>
    public string Origin => $"{SourceName} line {Triple.Line}";
}
