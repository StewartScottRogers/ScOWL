using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using ScOWL.Rdf;
using ScOWL.Rdf.Syntax;

namespace ScOWL.Formats.OwlXml;

/// <summary>Reads the names and values of one file: IRIs, short names, things without a name, and literals.</summary>
internal sealed partial class NameReader(string fileIri, ElementRules rules)
{
    // OWL gives every file these four.
    private readonly Dictionary<string, string> _prefixes = new(StringComparer.Ordinal)
    {
        ["owl"] = OwlTerms.Owl,
        ["rdf"] = OwlTerms.Rdf,
        ["rdfs"] = OwlTerms.Rdfs,
        ["xsd"] = OwlTerms.Xsd,
    };

    internal void AddPrefix(XElement prefix)
    {
        string name = Required(prefix, "name").Value;
        string iri = Required(prefix, "IRI").Value;
        if (!_prefixes.TryAdd(name, iri) && _prefixes[name] != iri)
        {
            throw rules.Error(prefix, $"the prefix '{name}:' already stands for <{_prefixes[name]}>.");
        }
    }

    internal Iri ReadIri(XAttribute attribute) => Resolve(attribute.Value.Trim(), attribute.Parent!, attribute);

    /// <summary>Reads the name of a class, property, datatype or individual.</summary>
    internal Iri ReadEntity(XElement element) => (element.Attribute("IRI"), element.Attribute("abbreviatedIRI")) switch
    {
        (XAttribute iri, null) => ReadIri(iri),
        (null, XAttribute shortName) => ReadShortName(shortName.Value, element, shortName),
        _ => throw rules.Error(element, $"<{element.Name.LocalName}> needs one of IRI and abbreviatedIRI."),
    };

    /// <summary>Reads an IRI that stands as text inside its element.</summary>
    internal Iri ReadIriElement(XElement element) => element.Name.LocalName switch
    {
        "IRI" or "Import" => Resolve(element.Value.Trim(), element, element),
        "AbbreviatedIRI" => ReadShortName(element.Value, element, element),
        _ => throw rules.Misplaced(element),
    };

    internal BlankNode ReadUnnamedIndividual(XElement element)
    {
        // The standard writes nodeID="a", and Protégé writes nodeID="_:a".
        XAttribute nodeId = Required(element, "nodeID");
        string label = nodeId.Value.StartsWith("_:", StringComparison.Ordinal) ? nodeId.Value[2..] : nodeId.Value;
        try
        {
            return new BlankNode(XmlConvert.VerifyNCName(label));
        }
        catch (Exception exception) when (exception is XmlException or ArgumentException)
        {
            throw rules.Error(nodeId, $"nodeID needs a plain name, not '{nodeId.Value}'.");
        }
    }

    internal Literal ReadLiteral(XElement element)
    {
        if (element.Name.LocalName != "Literal")
        {
            throw rules.Misplaced(element);
        }

        string? datatype = element.Attribute("datatypeIRI") is XAttribute attribute ? ReadIri(attribute).Value : null;
        if (datatype is not (null or OwlTerms.PlainLiteral or Vocabulary.RdfLangString))
        {
            return new Literal(element.Value, datatype);
        }

        // An empty xml:lang takes the language away.
        string? language = Inherited(element, "lang");
        return string.IsNullOrEmpty(language)
            ? new Literal(element.Value)
            : new Literal(element.Value, Vocabulary.RdfLangString, language.ToLowerInvariant());
    }

    internal XAttribute Required(XElement element, string attribute) =>
        element.Attribute(attribute) ?? throw rules.Error(element, $"<{element.Name.LocalName}> needs the attribute '{attribute}'.");

    // xml:base and xml:lang count for everything inside the element that has them.
    private static string? Inherited(XElement element, string name) =>
        element.AncestorsAndSelf()
            .Select(candidate => candidate.Attribute(XNamespace.Xml + name)?.Value)
            .FirstOrDefault(value => value is not null);

    private Iri ReadShortName(string written, XElement element, IXmlLineInfo place)
    {
        string shortName = written.Trim();
        int colon = shortName.IndexOf(':');
        if (colon < 0)
        {
            throw rules.Error(place, $"'{shortName}' is not a short name such as 'owl:Thing'.");
        }

        return _prefixes.TryGetValue(shortName[..colon], out string? start)
            ? Resolve(start + shortName[(colon + 1)..], element, place)
            : throw rules.Error(place, $"the prefix '{shortName[..colon]}:' is not declared.");
    }

    private Iri Resolve(string iri, XElement element, IXmlLineInfo place)
    {
        if (ForbiddenInIri().IsMatch(iri))
        {
            throw rules.Error(place, $"'{iri}' is not an IRI.");
        }

        string baseIri = Inherited(element, "base") ?? fileIri;
        return IriReference.Resolve(iri, baseIri) is string whole
            ? new Iri(whole)
            : throw rules.Error(place, $"<{iri}> cannot be made absolute from the base <{baseIri}>.");
    }

    [GeneratedRegex(@"[\x00-\x20<>""{}|^`\\]")]
    private static partial Regex ForbiddenInIri();
}
