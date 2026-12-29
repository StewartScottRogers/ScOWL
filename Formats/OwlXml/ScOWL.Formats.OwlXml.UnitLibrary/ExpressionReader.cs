using System.Xml.Linq;
using ScOWL.Rdf;

namespace ScOWL.Formats.OwlXml;

/// <summary>
/// Reads what axioms are about: classes, properties, datatypes and individuals. One without a name, such as
/// "everything with at least two owners", becomes a node with statements of its own, as the W3C's
/// "OWL 2 Mapping to RDF Graphs" says.
/// </summary>
internal sealed class ExpressionReader(Statements statements, NameReader names, ElementRules rules)
{
    internal RdfTerm ReadClass(XElement element) => element.Name.LocalName switch
    {
        "Class" => names.ReadEntity(element),
        "ObjectIntersectionOf" => ReadGroup(element, OwlTerms.Class, "intersectionOf", ReadClass, fewest: 2),
        "ObjectUnionOf" => ReadGroup(element, OwlTerms.Class, "unionOf", ReadClass, fewest: 2),
        "ObjectOneOf" => ReadGroup(element, OwlTerms.Class, "oneOf", ReadIndividual, fewest: 1),
        "ObjectComplementOf" => ReadComplement(element, OwlTerms.Class, "complementOf", ReadClass),
        "ObjectSomeValuesFrom" => ReadRestriction(element, "someValuesFrom", ReadObjectProperty, ReadClass),
        "ObjectAllValuesFrom" => ReadRestriction(element, "allValuesFrom", ReadObjectProperty, ReadClass),
        "ObjectHasValue" => ReadRestriction(element, "hasValue", ReadObjectProperty, ReadIndividual),
        "ObjectHasSelf" => ReadHasSelf(element),
        "ObjectMinCardinality" => ReadCardinality(element, "minCardinality", "minQualifiedCardinality", "onClass", ReadObjectProperty, ReadClass),
        "ObjectMaxCardinality" => ReadCardinality(element, "maxCardinality", "maxQualifiedCardinality", "onClass", ReadObjectProperty, ReadClass),
        "ObjectExactCardinality" => ReadCardinality(element, "cardinality", "qualifiedCardinality", "onClass", ReadObjectProperty, ReadClass),
        "DataSomeValuesFrom" => ReadDataValues(element, "someValuesFrom"),
        "DataAllValuesFrom" => ReadDataValues(element, "allValuesFrom"),
        "DataHasValue" => ReadRestriction(element, "hasValue", ReadDataProperty, names.ReadLiteral),
        "DataMinCardinality" => ReadCardinality(element, "minCardinality", "minQualifiedCardinality", "onDataRange", ReadDataProperty, ReadDataRange),
        "DataMaxCardinality" => ReadCardinality(element, "maxCardinality", "maxQualifiedCardinality", "onDataRange", ReadDataProperty, ReadDataRange),
        "DataExactCardinality" => ReadCardinality(element, "cardinality", "qualifiedCardinality", "onDataRange", ReadDataProperty, ReadDataRange),
        _ => throw rules.Misplaced(element),
    };

    internal RdfTerm ReadDataRange(XElement element) => element.Name.LocalName switch
    {
        "Datatype" => names.ReadEntity(element),
        "DataIntersectionOf" => ReadGroup(element, OwlTerms.Datatype, "intersectionOf", ReadDataRange, fewest: 2),
        "DataUnionOf" => ReadGroup(element, OwlTerms.Datatype, "unionOf", ReadDataRange, fewest: 2),
        "DataOneOf" => ReadGroup(element, OwlTerms.Datatype, "oneOf", names.ReadLiteral, fewest: 1),
        "DataComplementOf" => ReadComplement(element, OwlTerms.Datatype, "datatypeComplementOf", ReadDataRange),
        "DatatypeRestriction" => ReadDatatypeRestriction(element),
        _ => throw rules.Misplaced(element),
    };

    internal RdfTerm ReadObjectProperty(XElement element)
    {
        if (element.Name.LocalName != "ObjectInverseOf")
        {
            return ReadNamed(element, "ObjectProperty");
        }

        BlankNode inverse = statements.CreateUnnamedNode();
        statements.Add(inverse, OwlTerms.InOwl("inverseOf"), ReadInverted(element), element);
        return inverse;
    }

    /// <summary>Reads the property that an <c>ObjectInverseOf</c> turns around.</summary>
    internal Iri ReadInverted(XElement inverse) => ReadNamed(rules.PartsOf(inverse, 1, 1)[0], "ObjectProperty");

    internal RdfTerm ReadDataProperty(XElement element) => ReadNamed(element, "DataProperty");

    internal RdfTerm ReadAnyProperty(XElement element) =>
        element.Name.LocalName == "DataProperty" ? ReadDataProperty(element) : ReadObjectProperty(element);

    internal RdfTerm ReadIndividual(XElement element) =>
        element.Name.LocalName == "AnonymousIndividual" ? names.ReadUnnamedIndividual(element) : ReadNamed(element, "NamedIndividual");

    internal Iri ReadNamed(XElement element, string kind) =>
        element.Name.LocalName == kind ? names.ReadEntity(element) : throw rules.Misplaced(element);

    internal RdfTerm ReadList(IEnumerable<XElement> elements, Func<XElement, RdfTerm> read, XElement place) =>
        statements.AddList(elements.Select(read).ToArray(), place);

    private BlankNode ReadGroup(XElement element, Iri type, string predicate, Func<XElement, RdfTerm> read, int fewest)
    {
        XElement[] parts = rules.PartsOf(element, fewest);
        BlankNode node = statements.CreateUnnamedNode(type, element);
        statements.Add(node, OwlTerms.InOwl(predicate), ReadList(parts, read, element), element);
        return node;
    }

    private BlankNode ReadComplement(XElement element, Iri type, string predicate, Func<XElement, RdfTerm> read)
    {
        XElement part = rules.PartsOf(element, 1, 1)[0];
        BlankNode node = statements.CreateUnnamedNode(type, element);
        statements.Add(node, OwlTerms.InOwl(predicate), read(part), element);
        return node;
    }

    private BlankNode ReadRestriction(XElement element, string predicate, Func<XElement, RdfTerm> readProperty, Func<XElement, RdfTerm> readValue)
    {
        XElement[] parts = rules.PartsOf(element, 2, 2);
        BlankNode node = CreateRestriction(element, readProperty(parts[0]));
        statements.Add(node, OwlTerms.InOwl(predicate), readValue(parts[1]), element);
        return node;
    }

    private BlankNode ReadHasSelf(XElement element)
    {
        BlankNode node = CreateRestriction(element, ReadObjectProperty(rules.PartsOf(element, 1, 1)[0]));
        statements.Add(node, OwlTerms.InOwl("hasSelf"), new Literal("true", Vocabulary.XsdBoolean), element);
        return node;
    }

    private BlankNode ReadCardinality(
        XElement element,
        string predicate,
        string predicateWithKind,
        string kindPredicate,
        Func<XElement, RdfTerm> readProperty,
        Func<XElement, RdfTerm> readKind)
    {
        XElement[] parts = rules.PartsOf(element, 1, 2);
        XAttribute cardinality = names.Required(element, "cardinality");
        string number = cardinality.Value.Trim();
        if (number.Length == 0 || !number.All(char.IsAsciiDigit))
        {
            throw rules.Error(cardinality, $"cardinality needs a whole number, not '{cardinality.Value}'.");
        }

        BlankNode node = CreateRestriction(element, readProperty(parts[0]));
        bool hasKind = parts.Length == 2;
        statements.Add(node, OwlTerms.InOwl(hasKind ? predicateWithKind : predicate), new Literal(number, OwlTerms.NonNegativeInteger), element);
        if (hasKind)
        {
            statements.Add(node, OwlTerms.InOwl(kindPredicate), readKind(parts[1]), element);
        }

        return node;
    }

    // The only restrictions that can be about several properties at once.
    private BlankNode ReadDataValues(XElement element, string predicate)
    {
        XElement[] parts = rules.PartsOf(element, 2);
        if (parts.Length == 2)
        {
            return ReadRestriction(element, predicate, ReadDataProperty, ReadDataRange);
        }

        BlankNode node = statements.CreateUnnamedNode(OwlTerms.InOwl("Restriction"), element);
        statements.Add(node, OwlTerms.InOwl("onProperties"), ReadList(parts[..^1], ReadDataProperty, element), element);
        statements.Add(node, OwlTerms.InOwl(predicate), ReadDataRange(parts[^1]), element);
        return node;
    }

    private BlankNode ReadDatatypeRestriction(XElement element)
    {
        XElement[] parts = rules.PartsOf(element, 2);
        BlankNode node = statements.CreateUnnamedNode(OwlTerms.Datatype, element);
        statements.Add(node, OwlTerms.InOwl("onDatatype"), ReadNamed(parts[0], "Datatype"), element);
        statements.Add(node, OwlTerms.InOwl("withRestrictions"), ReadList(parts[1..], ReadFacet, element), element);
        return node;
    }

    private RdfTerm ReadFacet(XElement element)
    {
        if (element.Name.LocalName != "FacetRestriction")
        {
            throw rules.Misplaced(element);
        }

        Iri facet = names.ReadIri(names.Required(element, "facet"));
        BlankNode node = statements.CreateUnnamedNode();
        statements.Add(node, facet, names.ReadLiteral(rules.PartsOf(element, 1, 1)[0]), element);
        return node;
    }

    private BlankNode CreateRestriction(XElement element, RdfTerm property)
    {
        BlankNode node = statements.CreateUnnamedNode(OwlTerms.InOwl("Restriction"), element);
        statements.Add(node, OwlTerms.InOwl("onProperty"), property, element);
        return node;
    }
}
