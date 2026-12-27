namespace ScOWL.Rdf;

/// <summary>
/// Reads one text format. To support another format, write one of these in a project of its own under
/// <c>Formats/</c> and add it to <c>ReaderCatalogue</c>. A reader keeps no state between calls.
/// </summary>
public interface IRdfReader
{
    /// <summary>Gets the format's name, such as <c>Turtle</c>.</summary>
    string Name { get; }

    /// <summary>Gets the file name endings of the format, in lower case with their dot, such as <c>.ttl</c>.</summary>
    IReadOnlyList<string> FileExtensions { get; }

    /// <summary>Reads every statement of one file.</summary>
    /// <param name="text">The file's text.</param>
    /// <param name="baseIri">The IRI that relative IRIs start from, unless the file names another.</param>
    /// <param name="sourceName">The file's name, for messages.</param>
    /// <returns>The statements, in the order they stand.</returns>
    /// <exception cref="RdfFormatException">The file breaks the format's rules.</exception>
    IEnumerable<Triple> Read(TextReader text, string baseIri, string sourceName);
}
