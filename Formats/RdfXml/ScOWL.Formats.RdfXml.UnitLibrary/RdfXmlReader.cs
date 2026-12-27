using ScOWL.Rdf;

namespace ScOWL.Formats.RdfXml;

/// <summary>Reads RDF/XML, the W3C's XML format for RDF. Many tools save their .owl files in it.</summary>
public sealed class RdfXmlReader : IRdfReader
{
    /// <inheritdoc/>
    public string Name => "RDF/XML";

    /// <inheritdoc/>
    public IReadOnlyList<string> FileExtensions { get; } = [".rdf", ".owl"];

    /// <inheritdoc/>
    public IEnumerable<Triple> Read(TextReader text, string baseIri, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(baseIri);
        ArgumentNullException.ThrowIfNull(sourceName);
        return new RdfXmlParser(sourceName).ReadAll(text, baseIri);
    }
}
