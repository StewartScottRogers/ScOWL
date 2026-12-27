using ScOWL.Rdf;

namespace ScOWL.Formats.Turtle;

/// <summary>Reads Turtle, the W3C's plain-text format for RDF.</summary>
public sealed class TurtleReader : IRdfReader
{
    /// <inheritdoc/>
    public string Name => "Turtle";

    /// <inheritdoc/>
    public IReadOnlyList<string> FileExtensions { get; } = [".ttl"];

    /// <inheritdoc/>
    public IEnumerable<Triple> Read(TextReader text, string baseIri, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(baseIri);
        ArgumentNullException.ThrowIfNull(sourceName);
        return new TurtleParser(text.ReadToEnd(), baseIri, sourceName).ReadAll();
    }
}
