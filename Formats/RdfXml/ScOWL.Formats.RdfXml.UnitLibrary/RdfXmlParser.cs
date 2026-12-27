using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using ScOWL.Rdf;
using ScOWL.Rdf.Syntax;

namespace ScOWL.Formats.RdfXml;

/// <summary>
/// Turns one RDF/XML text into statements. In this format, elements for things and elements for properties
/// take turns: a thing holds properties, and a property holds at most one thing.
/// </summary>
internal sealed partial class RdfXmlParser(string sourceName)
{
    // Deeper nesting than anybody writes; without a limit, a hostile file could end the process.
    private const int DeepestNesting = 400;

    // Files may define short names for long ones. A hostile file could make a few of them grow without end.
    private const long MostCharactersFromEntities = 20_000_000;

    private static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
    private static readonly XName Root = Rdf + "RDF";
    private static readonly XName Description = Rdf + "Description";
    private static readonly XName ListItem = Rdf + "li";
    private static readonly XName About = Rdf + "about";
    private static readonly XName Id = Rdf + "ID";
    private static readonly XName NodeId = Rdf + "nodeID";
    private static readonly XName Resource = Rdf + "resource";
    private static readonly XName Datatype = Rdf + "datatype";
    private static readonly XName ParseType = Rdf + "parseType";

    private static readonly XName[] SyntaxNames =
        [Root, About, Id, NodeId, Resource, Datatype, ParseType, Rdf + "aboutEach", Rdf + "aboutEachPrefix", Rdf + "bagID"];

    private readonly List<Triple> _triples = [];
    private readonly HashSet<string> _ids = new(StringComparer.Ordinal);
    private int _unnamedNodes;

    internal List<Triple> ReadAll(TextReader text, string baseIri)
    {
        XElement root = LoadXml(text.ReadToEnd());
        Scope scope = new(baseIri, Language: null);
        if (root.Name != Root)
        {
            ReadThing(root, scope);
            return _triples;
        }

        RefuseOtherAttributes(root);
        RefuseText(root);
        Scope inner = scope.Enter(root);
        foreach (XElement thing in root.Elements())
        {
            ReadThing(thing, inner);
        }

        return _triples;
    }

    [GeneratedRegex(@"[\x00-\x20<>""{}|^`\\]")]
    private static partial Regex ForbiddenInIri();

    [GeneratedRegex(@" Line \d+, position \d+\.$")]
    private static partial Regex PlaceInMessage();

    private static bool IsForXmlItself(XAttribute attribute) =>
        attribute.IsNamespaceDeclaration || attribute.Name.Namespace == XNamespace.Xml;

    private XElement LoadXml(string text)
    {
        // Never opens another file or address that the text points to.
        XmlReaderSettings settings = new()
        {
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = null,
            MaxCharactersFromEntities = MostCharactersFromEntities,
        };
        try
        {
            ThrowIfNestedTooDeep(text, settings);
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
    private void ThrowIfNestedTooDeep(string text, XmlReaderSettings settings)
    {
        using XmlReader reader = XmlReader.Create(new StringReader(text), settings);
        while (reader.Read())
        {
            if (reader.Depth > DeepestNesting)
            {
                throw Error((IXmlLineInfo)reader, $"elements are nested more than {DeepestNesting} deep.");
            }
        }
    }

    private RdfTerm ReadThing(XElement element, Scope outer)
    {
        if (element.Name == ListItem || SyntaxNames.Contains(element.Name))
        {
            throw Error(element, $"<{element.Name.LocalName}> cannot stand for a thing.");
        }

        Scope scope = outer.Enter(element);
        RdfTerm subject = ReadSubject(element, scope);
        if (element.Name != Description)
        {
            Add(subject, new Iri(Vocabulary.RdfType), new Iri(IriOf(element)), element);
        }

        ReadPropertyAttributes(element, subject, scope, About, Id, NodeId);
        ReadProperties(element, subject, scope);
        return subject;
    }

    private RdfTerm ReadSubject(XElement element, Scope scope)
    {
        XAttribute[] names = element.Attributes()
            .Where(attribute => attribute.Name == About || attribute.Name == Id || attribute.Name == NodeId)
            .ToArray();
        return names switch
        {
            [] => CreateUnnamedNode(),
            [XAttribute about] when about.Name == About => ResolveIri(about, scope),
            [XAttribute id] when id.Name == Id => ReadNewId(id, scope),
            [XAttribute nodeId] => ReadNodeId(nodeId),
            _ => throw Error(names[1], "a thing can have only one of rdf:about, rdf:ID and rdf:nodeID."),
        };
    }

    private void ReadProperties(XElement element, RdfTerm subject, Scope scope)
    {
        RefuseText(element);
        int listItems = 0;
        foreach (XElement property in element.Elements())
        {
            if (property.Name == Description || SyntaxNames.Contains(property.Name))
            {
                throw Error(property, $"<{property.Name.LocalName}> cannot stand for a property.");
            }

            Iri predicate = property.Name == ListItem
                ? new Iri($"{Rdf.NamespaceName}_{++listItems}")
                : new Iri(IriOf(property));
            Scope inner = scope.Enter(property);
            RdfTerm value = ReadValue(property, inner);
            Add(subject, predicate, value, property);
            if (property.Attribute(Id) is XAttribute id)
            {
                AddStatementAboutStatement(ReadNewId(id, inner), subject, predicate, value, property);
            }
        }
    }

    private RdfTerm ReadValue(XElement property, Scope scope)
    {
        if (property.Attribute(ParseType) is XAttribute parseType)
        {
            RefuseOtherAttributes(property, Id, ParseType);
            return parseType.Value switch
            {
                "Resource" => ReadUnnamedThing(property, scope),
                "Collection" => ReadCollection(property, scope),

                // RDF/XML says that every other value means the same as Literal.
                _ => new Literal(string.Concat(property.Nodes().Select(node => node.ToString(SaveOptions.DisableFormatting))), Vocabulary.RdfXmlLiteral),
            };
        }

        XElement[] things = property.Elements().Take(2).ToArray();
        if (things.Length > 0)
        {
            RefuseOtherAttributes(property, Id);
            RefuseText(property);
            return things.Length == 1
                ? ReadThing(things[0], scope)
                : throw Error(things[1], "a property can hold only one thing. Repeat the property for each value.");
        }

        if (property.Attribute(Datatype) is XAttribute datatype)
        {
            RefuseOtherAttributes(property, Id, Datatype);
            return new Literal(property.Value, ResolveIri(datatype, scope).Value);
        }

        bool isAboutAThing = property.Attributes().Any(attribute => !IsForXmlItself(attribute) && attribute.Name != Id);
        if (!isAboutAThing)
        {
            return CreateText(property.Value, scope);
        }

        RefuseText(property);
        return ReadThingInAttributes(property, scope);
    }

    private RdfTerm ReadThingInAttributes(XElement property, Scope scope)
    {
        RdfTerm thing = (property.Attribute(Resource), property.Attribute(NodeId)) switch
        {
            (XAttribute, XAttribute nodeId) => throw Error(nodeId, "a property can have only one of rdf:resource and rdf:nodeID."),
            (XAttribute resource, null) => ResolveIri(resource, scope),
            (null, XAttribute nodeId) => ReadNodeId(nodeId),
            _ => CreateUnnamedNode(),
        };
        ReadPropertyAttributes(property, thing, scope, Id, Resource, NodeId);
        return thing;
    }

    private BlankNode ReadUnnamedThing(XElement property, Scope scope)
    {
        BlankNode thing = CreateUnnamedNode();
        ReadProperties(property, thing, scope);
        return thing;
    }

    private RdfTerm ReadCollection(XElement property, Scope scope)
    {
        RefuseText(property);
        (RdfTerm Item, XElement Element)[] items = property.Elements()
            .Select(element => (ReadThing(element, scope), element))
            .ToArray();
        RdfTerm rest = new Iri(Vocabulary.RdfNil);
        foreach ((RdfTerm item, XElement element) in Enumerable.Reverse(items))
        {
            BlankNode node = CreateUnnamedNode();
            Add(node, new Iri(Vocabulary.RdfFirst), item, element);
            Add(node, new Iri(Vocabulary.RdfRest), rest, element);
            rest = node;
        }

        return rest;
    }

    // A short text can be an attribute of the thing instead of an element inside it.
    private void ReadPropertyAttributes(XElement element, RdfTerm subject, Scope scope, params XName[] alreadyRead)
    {
        IEnumerable<XAttribute> properties = element.Attributes()
            .Where(attribute => !IsForXmlItself(attribute) && !alreadyRead.Contains(attribute.Name));
        foreach (XAttribute property in properties)
        {
            bool isMisplaced = property.Name == Description || property.Name == ListItem || SyntaxNames.Contains(property.Name);
            if (isMisplaced || property.Name.Namespace == XNamespace.None)
            {
                throw Refuse(property);
            }

            Iri predicate = new(property.Name.NamespaceName + property.Name.LocalName);
            RdfTerm value = predicate.Value == Vocabulary.RdfType ? ResolveIri(property, scope) : CreateText(property.Value, scope);
            Add(subject, predicate, value, element);
        }
    }

    private void AddStatementAboutStatement(Iri statement, RdfTerm subject, Iri predicate, RdfTerm value, XElement element)
    {
        Add(statement, new Iri(Vocabulary.RdfType), new Iri(Vocabulary.RdfStatement), element);
        Add(statement, new Iri(Vocabulary.RdfSubject), subject, element);
        Add(statement, new Iri(Vocabulary.RdfPredicate), predicate, element);
        Add(statement, new Iri(Vocabulary.RdfObject), value, element);
    }

    private Iri ReadNewId(XAttribute id, Scope scope)
    {
        ThrowIfNotAName(id);
        string iri = Resolve(id, "#" + id.Value, scope);
        return _ids.Add(iri)
            ? new Iri(iri)
            : throw Error(id, $"the rdf:ID '{id.Value}' is used twice. Use rdf:about to say more about the same thing.");
    }

    private BlankNode ReadNodeId(XAttribute nodeId)
    {
        ThrowIfNotAName(nodeId);
        return new BlankNode(nodeId.Value);
    }

    private void ThrowIfNotAName(XAttribute attribute)
    {
        try
        {
            XmlConvert.VerifyNCName(attribute.Value);
        }
        catch (Exception exception) when (exception is XmlException or ArgumentException)
        {
            throw Error(attribute, $"rdf:{attribute.Name.LocalName} needs a plain name, not '{attribute.Value}'.");
        }
    }

    private Iri ResolveIri(XAttribute attribute, Scope scope) => new(Resolve(attribute, attribute.Value, scope));

    private string Resolve(XAttribute attribute, string iri, Scope scope)
    {
        if (ForbiddenInIri().IsMatch(iri))
        {
            throw Error(attribute, $"'{iri}' is not an IRI.");
        }

        return IriReference.Resolve(iri, scope.BaseIri)
            ?? throw Error(attribute, $"<{iri}> cannot be made absolute from the base <{scope.BaseIri}>.");
    }

    private string IriOf(XElement element) =>
        element.Name.Namespace == XNamespace.None
            ? throw Error(element, $"<{element.Name.LocalName}> needs a namespace.")
            : element.Name.NamespaceName + element.Name.LocalName;

    private void RefuseOtherAttributes(XElement element, params XName[] supported)
    {
        XAttribute? other = element.Attributes()
            .FirstOrDefault(attribute => !IsForXmlItself(attribute) && !supported.Contains(attribute.Name));
        if (other is not null)
        {
            throw Refuse(other);
        }
    }

    private void RefuseText(XElement element)
    {
        XText? text = element.Nodes()
            .OfType<XText>()
            .FirstOrDefault(node => !string.IsNullOrWhiteSpace(node.Value));
        if (text is not null)
        {
            throw Error(text, $"text cannot stand here, inside <{element.Name.LocalName}>.");
        }
    }

    private RdfFormatException Refuse(XAttribute attribute) =>
        attribute.Name.Namespace == XNamespace.None
            ? Error(attribute, $"the attribute '{attribute.Name.LocalName}' needs a namespace. If this file is OWL/XML, save it as RDF/XML or Turtle.")
            : Error(attribute, $"the attribute '{attribute.Name.LocalName}' cannot stand here.");

    private RdfFormatException Error(IXmlLineInfo place, string problem) =>
        new(sourceName, place.LineNumber, place.LinePosition, problem);

    private void Add(RdfTerm subject, Iri predicate, RdfTerm value, IXmlLineInfo place) =>
        _triples.Add(new Triple(subject, predicate, value, place.LineNumber));

    private static Literal CreateText(string text, Scope scope) =>
        scope.Language is null ? new Literal(text) : new Literal(text, Vocabulary.RdfLangString, scope.Language);

    // The space keeps these apart from every label a file can hold.
    private BlankNode CreateUnnamedNode() => new($" {++_unnamedNodes}");
}
