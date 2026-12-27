using System.Xml.Linq;

namespace ScOWL.Formats.RdfXml;

/// <summary>What an element passes on to the elements inside it.</summary>
/// <param name="BaseIri">The IRI that relative IRIs start from.</param>
/// <param name="Language">The language of texts, or null.</param>
internal sealed record Scope(string BaseIri, string? Language)
{
    internal Scope Enter(XElement element)
    {
        string? baseIri = element.Attribute(XNamespace.Xml + "base")?.Value;
        string? language = element.Attribute(XNamespace.Xml + "lang")?.Value;
        return new Scope(
            baseIri ?? BaseIri,
            language is null ? Language : LanguageOf(language));
    }

    // An empty xml:lang takes the language away.
    private static string? LanguageOf(string written) => written.Length == 0 ? null : written.ToLowerInvariant();
}
