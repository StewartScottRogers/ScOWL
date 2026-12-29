using System.Xml.Linq;
using ScOWL.Rdf;
using ScOWL.Rdf.Syntax;

namespace ScOWL.Formats.OwlXml;

/// <summary>
/// Turns one OWL/XML text into the statements that the W3C's "OWL 2 Mapping to RDF Graphs" gives for it, so that
/// an ontology means the same in this format as in Turtle. The file is a list of axioms, such as SubClassOf.
/// </summary>
internal sealed class OwlXmlParser
{
    private static readonly XName Root = XName.Get("Ontology", OwlTerms.Owl);
    private static readonly XName AnnotationName = XName.Get("Annotation", OwlTerms.Owl);

    private readonly string _sourceName;
    private readonly Statements _statements = new();
    private readonly ElementRules _rules;
    private readonly NameReader _names;
    private readonly ExpressionReader _expressions;

    internal OwlXmlParser(string baseIri, string sourceName)
    {
        _sourceName = sourceName;
        _rules = new ElementRules(sourceName);
        _names = new NameReader(baseIri, _rules);
        _expressions = new ExpressionReader(_statements, _names, _rules);
    }

    internal IReadOnlyList<Triple> ReadAll(TextReader text)
    {
        XElement root = SafeXml.Load(text.ReadToEnd(), _sourceName);
        if (root.Name != Root)
        {
            throw _rules.Error(root, $"an OWL/XML file starts with <Ontology> of the namespace {OwlTerms.Owl}, not with <{root.Name.LocalName}>. If this file is RDF/XML, give its name the ending .rdf or .owl.");
        }

        _rules.Check(root);
        foreach (XElement prefix in root.Elements(XName.Get("Prefix", OwlTerms.Owl)))
        {
            _names.AddPrefix(prefix);
        }

        ReadOntology(root);
        foreach (XElement axiom in root.Elements().Where(element => element.Name.LocalName is not ("Prefix" or "Import" or "Annotation")))
        {
            ReadAxiom(axiom);
        }

        return _statements.All;
    }

    private void ReadOntology(XElement root)
    {
        XElement[] imports = root.Elements(XName.Get("Import", OwlTerms.Owl)).ToArray();
        XAttribute? name = root.Attribute("ontologyIRI");
        XAttribute? version = root.Attribute("versionIRI");
        if (name is null && version is not null)
        {
            throw _rules.Error(version, "an ontology with a versionIRI needs an ontologyIRI too.");
        }

        if (name is null && imports.Length == 0 && !root.Elements(AnnotationName).Any())
        {
            // The file says nothing about the ontology itself.
            return;
        }

        RdfTerm ontology = name is null ? _statements.CreateUnnamedNode() : _names.ReadIri(name);
        _statements.Add(ontology, OwlTerms.Type, OwlTerms.InOwl("Ontology"), root);
        if (version is not null)
        {
            _statements.Add(ontology, OwlTerms.InOwl("versionIRI"), _names.ReadIri(version), root);
        }

        foreach (XElement import in imports)
        {
            _statements.Add(ontology, OwlTerms.InOwl("imports"), _names.ReadIriElement(import), import);
        }

        ReadAnnotations(root, ontology);
    }

    private void ReadAxiom(XElement axiom)
    {
        switch (axiom.Name.LocalName)
        {
            case "Declaration":
                ReadDeclaration(axiom);
                break;

            case "SubClassOf":
                ReadPair(axiom, OwlTerms.SubClassOf, _expressions.ReadClass, _expressions.ReadClass);
                break;
            case "EquivalentClasses":
                ReadChain(axiom, "equivalentClass", _expressions.ReadClass);
                break;
            case "DisjointClasses":
                ReadAllDifferent(axiom, "disjointWith", "AllDisjointClasses", _expressions.ReadClass);
                break;
            case "DisjointUnion":
                ReadHeadAndList(axiom, "disjointUnionOf", element => _expressions.ReadNamed(element, "Class"), _expressions.ReadClass, fewest: 3);
                break;
            case "HasKey":
                ReadHeadAndList(axiom, "hasKey", _expressions.ReadClass, _expressions.ReadAnyProperty, fewest: 2);
                break;
            case "DatatypeDefinition":
                ReadPair(axiom, OwlTerms.InOwl("equivalentClass"), element => _expressions.ReadNamed(element, "Datatype"), _expressions.ReadDataRange);
                break;

            case "SubObjectPropertyOf":
                ReadSubObjectProperty(axiom);
                break;
            case "EquivalentObjectProperties":
                ReadChain(axiom, "equivalentProperty", _expressions.ReadObjectProperty);
                break;
            case "DisjointObjectProperties":
                ReadAllDifferent(axiom, "propertyDisjointWith", "AllDisjointProperties", _expressions.ReadObjectProperty);
                break;
            case "InverseObjectProperties":
                ReadPair(axiom, OwlTerms.InOwl("inverseOf"), _expressions.ReadObjectProperty, _expressions.ReadObjectProperty);
                break;
            case "ObjectPropertyDomain":
                ReadPair(axiom, OwlTerms.Domain, _expressions.ReadObjectProperty, _expressions.ReadClass);
                break;
            case "ObjectPropertyRange":
                ReadPair(axiom, OwlTerms.Range, _expressions.ReadObjectProperty, _expressions.ReadClass);
                break;
            case "FunctionalObjectProperty":
            case "InverseFunctionalObjectProperty":
            case "ReflexiveObjectProperty":
            case "IrreflexiveObjectProperty":
            case "SymmetricObjectProperty":
            case "AsymmetricObjectProperty":
            case "TransitiveObjectProperty":
                ReadTrait(axiom, TraitOf(axiom), _expressions.ReadObjectProperty);
                break;

            case "SubDataPropertyOf":
                ReadPair(axiom, OwlTerms.SubPropertyOf, _expressions.ReadDataProperty, _expressions.ReadDataProperty);
                break;
            case "EquivalentDataProperties":
                ReadChain(axiom, "equivalentProperty", _expressions.ReadDataProperty);
                break;
            case "DisjointDataProperties":
                ReadAllDifferent(axiom, "propertyDisjointWith", "AllDisjointProperties", _expressions.ReadDataProperty);
                break;
            case "DataPropertyDomain":
                ReadPair(axiom, OwlTerms.Domain, _expressions.ReadDataProperty, _expressions.ReadClass);
                break;
            case "DataPropertyRange":
                ReadPair(axiom, OwlTerms.Range, _expressions.ReadDataProperty, _expressions.ReadDataRange);
                break;
            case "FunctionalDataProperty":
                ReadTrait(axiom, "FunctionalProperty", _expressions.ReadDataProperty);
                break;

            case "SameIndividual":
                ReadChain(axiom, "sameAs", _expressions.ReadIndividual);
                break;
            case "DifferentIndividuals":
                ReadAllDifferent(axiom, "differentFrom", "AllDifferent", _expressions.ReadIndividual);
                break;
            case "ClassAssertion":
                ReadClassAssertion(axiom);
                break;
            case "ObjectPropertyAssertion":
                ReadObjectPropertyAssertion(axiom);
                break;
            case "DataPropertyAssertion":
                ReadAssertion(axiom, "DataProperty", _expressions.ReadIndividual, _names.ReadLiteral);
                break;
            case "NegativeObjectPropertyAssertion":
                ReadNegativeAssertion(axiom, _expressions.ReadObjectProperty, "targetIndividual", _expressions.ReadIndividual);
                break;
            case "NegativeDataPropertyAssertion":
                ReadNegativeAssertion(axiom, _expressions.ReadDataProperty, "targetValue", _names.ReadLiteral);
                break;

            case "AnnotationAssertion":
                ReadAssertion(axiom, "AnnotationProperty", ReadAnnotationSubject, ReadAnnotationValue);
                break;
            case "SubAnnotationPropertyOf":
                ReadPair(axiom, OwlTerms.SubPropertyOf, ReadAnnotationProperty, ReadAnnotationProperty);
                break;
            case "AnnotationPropertyDomain":
                ReadPair(axiom, OwlTerms.Domain, ReadAnnotationProperty, _names.ReadIriElement);
                break;
            case "AnnotationPropertyRange":
                ReadPair(axiom, OwlTerms.Range, ReadAnnotationProperty, _names.ReadIriElement);
                break;

            default:
                throw _rules.Misplaced(axiom);
        }
    }

    // <SymmetricObjectProperty> says owl:SymmetricProperty.
    private static string TraitOf(XElement axiom) => axiom.Name.LocalName.Replace("ObjectProperty", "Property", StringComparison.Ordinal);

    private void ReadDeclaration(XElement axiom)
    {
        XElement entity = _rules.PartsOf(axiom, 1, 1)[0];
        Iri type = entity.Name.LocalName switch
        {
            "Class" => OwlTerms.Class,
            "Datatype" => OwlTerms.Datatype,
            "ObjectProperty" => new Iri(Vocabulary.OwlObjectProperty),
            "DataProperty" => new Iri(Vocabulary.OwlDatatypeProperty),
            "AnnotationProperty" => OwlTerms.InOwl("AnnotationProperty"),
            "NamedIndividual" => OwlTerms.InOwl("NamedIndividual"),
            _ => throw _rules.Misplaced(entity),
        };
        Say(axiom, _names.ReadEntity(entity), OwlTerms.Type, type);
    }

    private void ReadPair(XElement axiom, Iri predicate, Func<XElement, RdfTerm> readFirst, Func<XElement, RdfTerm> readSecond)
    {
        XElement[] parts = _rules.PartsOf(axiom, 2, 2);
        Say(axiom, readFirst(parts[0]), predicate, readSecond(parts[1]));
    }

    // A, B and C are the same: A is the same as B, and B as C.
    private void ReadChain(XElement axiom, string predicate, Func<XElement, RdfTerm> read)
    {
        RdfTerm[] items = _rules.PartsOf(axiom, 2).Select(read).ToArray();
        foreach ((RdfTerm first, RdfTerm second) in items.Zip(items.Skip(1)))
        {
            Say(axiom, first, OwlTerms.InOwl(predicate), second);
        }
    }

    private void ReadAllDifferent(XElement axiom, string predicateForTwo, string typeForMore, Func<XElement, RdfTerm> read)
    {
        RdfTerm[] items = _rules.PartsOf(axiom, 2).Select(read).ToArray();
        if (items.Length == 2)
        {
            Say(axiom, items[0], OwlTerms.InOwl(predicateForTwo), items[1]);
            return;
        }

        BlankNode node = _statements.CreateUnnamedNode(OwlTerms.InOwl(typeForMore), axiom);
        _statements.Add(node, OwlTerms.InOwl("members"), _statements.AddList(items, axiom), axiom);
        ReadAnnotations(axiom, node);
    }

    private void ReadHeadAndList(XElement axiom, string predicate, Func<XElement, RdfTerm> readHead, Func<XElement, RdfTerm> readItem, int fewest)
    {
        XElement[] parts = _rules.PartsOf(axiom, fewest);
        Say(axiom, readHead(parts[0]), OwlTerms.InOwl(predicate), _expressions.ReadList(parts[1..], readItem, axiom));
    }

    private void ReadTrait(XElement axiom, string type, Func<XElement, RdfTerm> readProperty) =>
        Say(axiom, readProperty(_rules.PartsOf(axiom, 1, 1)[0]), OwlTerms.Type, OwlTerms.InOwl(type));

    private void ReadSubObjectProperty(XElement axiom)
    {
        XElement[] parts = _rules.PartsOf(axiom, 2, 2);
        if (parts[0].Name.LocalName != "ObjectPropertyChain")
        {
            ReadPair(axiom, OwlTerms.SubPropertyOf, _expressions.ReadObjectProperty, _expressions.ReadObjectProperty);
            return;
        }

        RdfTerm property = _expressions.ReadObjectProperty(parts[1]);
        RdfTerm chain = _expressions.ReadList(_rules.PartsOf(parts[0], 2), _expressions.ReadObjectProperty, parts[0]);
        Say(axiom, property, OwlTerms.InOwl("propertyChainAxiom"), chain);
    }

    private void ReadClassAssertion(XElement axiom)
    {
        XElement[] parts = _rules.PartsOf(axiom, 2, 2);
        RdfTerm type = _expressions.ReadClass(parts[0]);
        Say(axiom, _expressions.ReadIndividual(parts[1]), OwlTerms.Type, type);
    }

    private void ReadObjectPropertyAssertion(XElement axiom)
    {
        XElement[] parts = _rules.PartsOf(axiom, 3, 3);
        if (parts[0].Name.LocalName != "ObjectInverseOf")
        {
            ReadAssertion(axiom, "ObjectProperty", _expressions.ReadIndividual, _expressions.ReadIndividual);
            return;
        }

        // A predicate needs a name, so the statement is turned around instead.
        Iri property = _expressions.ReadInverted(parts[0]);
        Say(axiom, _expressions.ReadIndividual(parts[2]), property, _expressions.ReadIndividual(parts[1]));
    }

    private void ReadAssertion(XElement axiom, string propertyKind, Func<XElement, RdfTerm> readSubject, Func<XElement, RdfTerm> readValue)
    {
        XElement[] parts = _rules.PartsOf(axiom, 3, 3);
        Iri property = _expressions.ReadNamed(parts[0], propertyKind);
        Say(axiom, readSubject(parts[1]), property, readValue(parts[2]));
    }

    private void ReadNegativeAssertion(
        XElement axiom,
        Func<XElement, RdfTerm> readProperty,
        string targetPredicate,
        Func<XElement, RdfTerm> readTarget)
    {
        XElement[] parts = _rules.PartsOf(axiom, 3, 3);
        BlankNode node = _statements.CreateUnnamedNode(OwlTerms.InOwl("NegativePropertyAssertion"), axiom);
        _statements.Add(node, OwlTerms.InOwl("sourceIndividual"), _expressions.ReadIndividual(parts[1]), axiom);
        _statements.Add(node, OwlTerms.InOwl("assertionProperty"), readProperty(parts[0]), axiom);
        _statements.Add(node, OwlTerms.InOwl(targetPredicate), readTarget(parts[2]), axiom);
        ReadAnnotations(axiom, node);
    }

    private RdfTerm ReadAnnotationProperty(XElement element) => _expressions.ReadNamed(element, "AnnotationProperty");

    private RdfTerm ReadAnnotationSubject(XElement element) =>
        element.Name.LocalName == "AnonymousIndividual" ? _names.ReadUnnamedIndividual(element) : _names.ReadIriElement(element);

    private RdfTerm ReadAnnotationValue(XElement element) =>
        element.Name.LocalName == "Literal" ? _names.ReadLiteral(element) : ReadAnnotationSubject(element);

    /// <summary>Adds the statement of an axiom, and what the axiom's annotations say about that statement.</summary>
    private void Say(XElement axiom, RdfTerm subject, Iri predicate, RdfTerm value) =>
        Say(axiom, "Axiom", subject, predicate, value);

    private void Say(XElement element, string type, RdfTerm subject, Iri predicate, RdfTerm value)
    {
        _statements.Add(subject, predicate, value, element);
        if (!element.Elements(AnnotationName).Any())
        {
            return;
        }

        BlankNode statement = _statements.CreateUnnamedNode(OwlTerms.InOwl(type), element);
        _statements.Add(statement, OwlTerms.InOwl("annotatedSource"), subject, element);
        _statements.Add(statement, OwlTerms.InOwl("annotatedProperty"), predicate, element);
        _statements.Add(statement, OwlTerms.InOwl("annotatedTarget"), value, element);
        ReadAnnotations(element, statement);
    }

    // An annotation can have annotations of its own.
    private void ReadAnnotations(XElement element, RdfTerm subject)
    {
        foreach (XElement annotation in element.Elements(AnnotationName))
        {
            XElement[] parts = _rules.PartsOf(annotation, 2, 2);
            Iri property = _expressions.ReadNamed(parts[0], "AnnotationProperty");
            Say(annotation, "Annotation", subject, property, ReadAnnotationValue(parts[1]));
        }
    }
}
