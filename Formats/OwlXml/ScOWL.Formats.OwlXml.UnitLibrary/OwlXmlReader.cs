using ScOWL.Rdf;

namespace ScOWL.Formats.OwlXml;

/// <summary>Reads OWL/XML, the W3C's XML format for OWL. Protégé saves it in .owx files.</summary>
public sealed class OwlXmlReader : IRdfReader
{
    /// <inheritdoc/>
    public string Name => "OWL/XML";

    /// <inheritdoc/>
    public IReadOnlyList<string> FileExtensions { get; } = [".owx"];

    /// <inheritdoc/>
    public IEnumerable<Triple> Read(TextReader text, string baseIri, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(baseIri);
        ArgumentNullException.ThrowIfNull(sourceName);
        return new OwlXmlParser(baseIri, sourceName).ReadAll(text);
    }
}
