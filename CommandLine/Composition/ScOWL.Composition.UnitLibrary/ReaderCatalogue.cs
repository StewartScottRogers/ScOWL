using ScOWL.Formats.OwlXml;
using ScOWL.Formats.RdfXml;
using ScOWL.Formats.Turtle;
using ScOWL.Rdf;

namespace ScOWL.Composition;

/// <summary>Every ontology format. One line for each, so that people and agents who each add one never conflict.</summary>
public static class ReaderCatalogue
{
    /// <summary>Gets every format.</summary>
    public static IReadOnlyList<IRdfReader> All { get; } =
    [
        new TurtleReader(),
        new RdfXmlReader(),
        new OwlXmlReader(),
    ];
}
