using System.Xml;
using System.Xml.Linq;
using ScOWL.Rdf;

namespace ScOWL.Formats.OwlXml;

/// <summary>Which elements ScOWL knows, and what each may hold. Anything else is refused, never skipped.</summary>
internal sealed class ElementRules(string sourceName)
{
    private static readonly XNamespace SchemaInstance = "http://www.w3.org/2001/XMLSchema-instance";

    private static readonly HashSet<string> ElementsWithText = ["IRI", "AbbreviatedIRI", "Import", "Literal"];

    private static readonly Dictionary<string, string[]> AttributesByElement = CreateAttributesByElement();

    /// <summary>Checks an element and everything in it.</summary>
    internal void Check(XElement root)
    {
        foreach (XElement element in root.DescendantsAndSelf())
        {
            if (element.Name.NamespaceName != OwlTerms.Owl || !AttributesByElement.TryGetValue(element.Name.LocalName, out string[]? attributes))
            {
                throw Error(element, $"ScOWL does not know <{element.Name.LocalName}> in OWL/XML.");
            }

            CheckAttributes(element, attributes);
            CheckText(element);
        }
    }

    internal RdfFormatException Misplaced(XElement element) =>
        Error(element, $"<{element.Name.LocalName}> cannot stand here, inside <{element.Parent?.Name.LocalName}>.");

    internal RdfFormatException Error(IXmlLineInfo place, string problem) =>
        new(sourceName, place.LineNumber, place.LinePosition, problem);

    /// <summary>Gets the elements inside one, except its annotations.</summary>
    internal XElement[] PartsOf(XElement element, int fewest, int most = int.MaxValue)
    {
        XElement[] parts = element.Elements().Where(part => part.Name.LocalName != "Annotation").ToArray();
        if (parts.Length >= fewest && parts.Length <= most)
        {
            return parts;
        }

        string expected = fewest == most ? $"{fewest}" : most == int.MaxValue ? $"at least {fewest}" : $"{fewest} to {most}";
        throw Error(element, $"<{element.Name.LocalName}> needs {expected} elements inside it, not {parts.Length}.");
    }

    private void CheckAttributes(XElement element, string[] supported)
    {
        XAttribute? other = element.Attributes().FirstOrDefault(attribute =>
            !attribute.IsNamespaceDeclaration
            && attribute.Name.Namespace != XNamespace.Xml
            && attribute.Name.Namespace != SchemaInstance
            && !(attribute.Name.Namespace == XNamespace.None && supported.Contains(attribute.Name.LocalName)));
        if (other is not null)
        {
            throw Error(other, $"the attribute '{other.Name.LocalName}' cannot stand here, in <{element.Name.LocalName}>.");
        }
    }

    private void CheckText(XElement element)
    {
        if (ElementsWithText.Contains(element.Name.LocalName))
        {
            if (element.Elements().FirstOrDefault() is XElement inner)
            {
                throw Misplaced(inner);
            }

            return;
        }

        XText? text = element.Nodes().OfType<XText>().FirstOrDefault(node => !string.IsNullOrWhiteSpace(node.Value));
        if (text is not null)
        {
            throw Error(text, $"text cannot stand here, inside <{element.Name.LocalName}>.");
        }
    }

    private static Dictionary<string, string[]> CreateAttributesByElement()
    {
        Dictionary<string, string[]> rules = [];
        Allow(["ontologyIRI", "versionIRI"], "Ontology");
        Allow(["name", "IRI"], "Prefix");
        Allow(["IRI", "abbreviatedIRI"], "Class", "Datatype", "ObjectProperty", "DataProperty", "AnnotationProperty", "NamedIndividual");
        Allow(["nodeID"], "AnonymousIndividual");
        Allow(["datatypeIRI"], "Literal");
        Allow(["facet"], "FacetRestriction");
        Allow(
            ["cardinality"],
            "ObjectMinCardinality",
            "ObjectMaxCardinality",
            "ObjectExactCardinality",
            "DataMinCardinality",
            "DataMaxCardinality",
            "DataExactCardinality");
        Allow([], "Import", "Annotation", "IRI", "AbbreviatedIRI", "Declaration");
        Allow([], "ObjectInverseOf", "ObjectPropertyChain");
        Allow([], "DataIntersectionOf", "DataUnionOf", "DataComplementOf", "DataOneOf", "DatatypeRestriction");
        Allow([], "ObjectIntersectionOf", "ObjectUnionOf", "ObjectComplementOf", "ObjectOneOf");
        Allow([], "ObjectSomeValuesFrom", "ObjectAllValuesFrom", "ObjectHasValue", "ObjectHasSelf");
        Allow([], "DataSomeValuesFrom", "DataAllValuesFrom", "DataHasValue");
        Allow([], "SubClassOf", "EquivalentClasses", "DisjointClasses", "DisjointUnion", "HasKey", "DatatypeDefinition");
        Allow([], "SubObjectPropertyOf", "EquivalentObjectProperties", "DisjointObjectProperties", "InverseObjectProperties");
        Allow([], "ObjectPropertyDomain", "ObjectPropertyRange", "FunctionalObjectProperty", "InverseFunctionalObjectProperty");
        Allow([], "ReflexiveObjectProperty", "IrreflexiveObjectProperty", "SymmetricObjectProperty", "AsymmetricObjectProperty");
        Allow([], "TransitiveObjectProperty", "SubDataPropertyOf", "EquivalentDataProperties", "DisjointDataProperties");
        Allow([], "DataPropertyDomain", "DataPropertyRange", "FunctionalDataProperty");
        Allow([], "SameIndividual", "DifferentIndividuals", "ClassAssertion", "ObjectPropertyAssertion", "DataPropertyAssertion");
        Allow([], "NegativeObjectPropertyAssertion", "NegativeDataPropertyAssertion");
        Allow([], "AnnotationAssertion", "SubAnnotationPropertyOf", "AnnotationPropertyDomain", "AnnotationPropertyRange");
        return rules;

        void Allow(string[] attributes, params string[] elements)
        {
            foreach (string element in elements)
            {
                rules.Add(element, attributes);
            }
        }
    }
}
