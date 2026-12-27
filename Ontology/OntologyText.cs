using ScOWL.Formats.Turtle;

namespace ScOWL.Ontology;

/// <summary>Turns Turtle texts into a merged graph, for tests. Test projects link this file.</summary>
internal static class OntologyText
{
    private const string Prefixes = "@prefix ex: <http://example.com/> . @prefix rr: <http://www.w3.org/ns/r2rml#> . "
        + "@prefix owl: <http://www.w3.org/2002/07/owl#> . @prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> . "
        + "@prefix xsd: <http://www.w3.org/2001/XMLSchema#> . ";

    /// <summary>Merges files called 1.ttl, 2.ttl and so on.</summary>
    internal static OntologyGraph Merge(params string[] files) => OntologyGraph.Load(
        [.. files.Select((text, index) => new OntologySource($"{index + 1}.ttl", "http://base.example/", () => new StringReader(Prefixes + text)))],
        [new TurtleReader()]);
}
