using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace ScOWL.Rdf.Syntax;

/// <summary>Reads XML that may be hostile, in the same way for every format that is written in XML.</summary>
public static partial class SafeXml
{
    // Deeper nesting than anybody writes; without a limit, a hostile file could end the process.
    private const int DeepestNesting = 400;

    // Files may define short names for long ones. A hostile file could make a few of them grow without end.
    private const long MostCharactersFromEntities = 20_000_000;

    /// <summary>Reads a whole XML text. Never opens another file or address that the text points to.</summary>
    /// <param name="text">The text.</param>
    /// <param name="sourceName">The file's name, for messages.</param>
    /// <returns>The outermost element. Every element knows its line.</returns>
    /// <exception cref="RdfFormatException">The text is not XML, or is nested too deep.</exception>
    public static XElement Load(string text, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(sourceName);
        XmlReaderSettings settings = new()
        {
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = null,
            MaxCharactersFromEntities = MostCharactersFromEntities,
        };
        try
        {
            ThrowIfNestedTooDeep(text, settings, sourceName);
            using XmlReader reader = XmlReader.Create(new StringReader(text), settings);
            return XDocument.Load(reader, LoadOptions.SetLineInfo | LoadOptions.PreserveWhitespace).Root!;
        }
        catch (XmlException exception)
        {
            string problem = PlaceInMessage().Replace(exception.Message, string.Empty);
            throw new RdfFormatException(sourceName, Math.Max(1, exception.LineNumber), Math.Max(1, exception.LinePosition), problem);
        }
    }

    // Before the tree is built, because building a very deep one takes far longer than reading its text.
    private static void ThrowIfNestedTooDeep(string text, XmlReaderSettings settings, string sourceName)
    {
        using XmlReader reader = XmlReader.Create(new StringReader(text), settings);
        while (reader.Read())
        {
            if (reader.Depth > DeepestNesting)
            {
                IXmlLineInfo place = (IXmlLineInfo)reader;
                throw new RdfFormatException(sourceName, place.LineNumber, place.LinePosition, $"elements are nested more than {DeepestNesting} deep.");
            }
        }
    }

    [GeneratedRegex(@" Line \d+, position \d+\.$")]
    private static partial Regex PlaceInMessage();
}
