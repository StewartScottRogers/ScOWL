namespace ScOWL.Rdf;

/// <summary>The IRIs that RDF, RDF Schema, OWL and XML Schema define and ScOWL uses.</summary>
public static class Vocabulary
{
    private const string Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
    private const string Rdfs = "http://www.w3.org/2000/01/rdf-schema#";
    private const string Owl = "http://www.w3.org/2002/07/owl#";
    private const string Xsd = "http://www.w3.org/2001/XMLSchema#";

    /// <summary>rdf:type, which Turtle and SPARQL also write as <c>a</c>.</summary>
    public const string RdfType = Rdf + "type";

    /// <summary>rdf:first, an item of a list.</summary>
    public const string RdfFirst = Rdf + "first";

    /// <summary>rdf:rest, the rest of a list.</summary>
    public const string RdfRest = Rdf + "rest";

    /// <summary>rdf:nil, the empty list.</summary>
    public const string RdfNil = Rdf + "nil";

    /// <summary>rdf:langString, the datatype of a text with a language.</summary>
    public const string RdfLangString = Rdf + "langString";

    /// <summary>rdf:XMLLiteral, the datatype of a piece of XML.</summary>
    public const string RdfXmlLiteral = Rdf + "XMLLiteral";

    /// <summary>rdf:Statement, a statement that others can say something about.</summary>
    public const string RdfStatement = Rdf + "Statement";

    /// <summary>rdf:subject, what such a statement is about.</summary>
    public const string RdfSubject = Rdf + "subject";

    /// <summary>rdf:predicate, what such a statement says.</summary>
    public const string RdfPredicate = Rdf + "predicate";

    /// <summary>rdf:object, the value of such a statement.</summary>
    public const string RdfObject = Rdf + "object";

    /// <summary>rdf:Property.</summary>
    public const string RdfProperty = Rdf + "Property";

    /// <summary>rdfs:Class.</summary>
    public const string RdfsClass = Rdfs + "Class";

    /// <summary>rdfs:subClassOf.</summary>
    public const string RdfsSubClassOf = Rdfs + "subClassOf";

    /// <summary>rdfs:subPropertyOf.</summary>
    public const string RdfsSubPropertyOf = Rdfs + "subPropertyOf";

    /// <summary>rdfs:domain, the class that has a property.</summary>
    public const string RdfsDomain = Rdfs + "domain";

    /// <summary>rdfs:range, the class or datatype of a property's values.</summary>
    public const string RdfsRange = Rdfs + "range";

    /// <summary>rdfs:label, a name for people.</summary>
    public const string RdfsLabel = Rdfs + "label";

    /// <summary>rdfs:comment, a description for people.</summary>
    public const string RdfsComment = Rdfs + "comment";

    /// <summary>owl:Class.</summary>
    public const string OwlClass = Owl + "Class";

    /// <summary>owl:ObjectProperty, a property whose values are things.</summary>
    public const string OwlObjectProperty = Owl + "ObjectProperty";

    /// <summary>owl:DatatypeProperty, a property whose values are literals.</summary>
    public const string OwlDatatypeProperty = Owl + "DatatypeProperty";

    /// <summary>owl:equivalentClass, two classes with the same things.</summary>
    public const string OwlEquivalentClass = Owl + "equivalentClass";

    /// <summary>owl:disjointUnionOf, a class that is divided into others.</summary>
    public const string OwlDisjointUnionOf = Owl + "disjointUnionOf";

    /// <summary>owl:unionOf, everything in any of some classes.</summary>
    public const string OwlUnionOf = Owl + "unionOf";

    /// <summary>owl:intersectionOf, everything in all of some classes.</summary>
    public const string OwlIntersectionOf = Owl + "intersectionOf";

    /// <summary>owl:oneOf, a class whose things are listed.</summary>
    public const string OwlOneOf = Owl + "oneOf";

    /// <summary>owl:onProperty, the property that a restriction is about.</summary>
    public const string OwlOnProperty = Owl + "onProperty";

    /// <summary>owl:equivalentProperty, two properties that mean the same.</summary>
    public const string OwlEquivalentProperty = Owl + "equivalentProperty";

    /// <summary>owl:inverseOf, two properties that say the same from two sides.</summary>
    public const string OwlInverseOf = Owl + "inverseOf";

    /// <summary>owl:propertyChainAxiom, a property that follows from some others in a row.</summary>
    public const string OwlPropertyChainAxiom = Owl + "propertyChainAxiom";

    /// <summary>owl:hasKey, the properties that tell the things of a class apart.</summary>
    public const string OwlHasKey = Owl + "hasKey";

    /// <summary>owl:sameAs, two IRIs of one thing.</summary>
    public const string OwlSameAs = Owl + "sameAs";

    /// <summary>owl:imports, another ontology that belongs to this one.</summary>
    public const string OwlImports = Owl + "imports";

    /// <summary>owl:SymmetricProperty, the class of properties that hold in both directions.</summary>
    public const string OwlSymmetricProperty = Owl + "SymmetricProperty";

    /// <summary>owl:TransitiveProperty, the class of properties that reach on from thing to thing.</summary>
    public const string OwlTransitiveProperty = Owl + "TransitiveProperty";

    /// <summary>owl:ReflexiveProperty, the class of properties that everything has with itself.</summary>
    public const string OwlReflexiveProperty = Owl + "ReflexiveProperty";

    /// <summary>owl:AnnotationProperty, the class of properties that are only notes.</summary>
    public const string OwlAnnotationProperty = Owl + "AnnotationProperty";

    /// <summary>owl:Ontology, the class of ontologies.</summary>
    public const string OwlOntology = Owl + "Ontology";

    /// <summary>rdfs:Datatype, the class of datatypes.</summary>
    public const string RdfsDatatype = Rdfs + "Datatype";

    /// <summary>xsd:string.</summary>
    public const string XsdString = Xsd + "string";

    /// <summary>xsd:integer.</summary>
    public const string XsdInteger = Xsd + "integer";

    /// <summary>xsd:decimal.</summary>
    public const string XsdDecimal = Xsd + "decimal";

    /// <summary>xsd:double.</summary>
    public const string XsdDouble = Xsd + "double";

    /// <summary>xsd:boolean.</summary>
    public const string XsdBoolean = Xsd + "boolean";

    /// <summary>xsd:date.</summary>
    public const string XsdDate = Xsd + "date";

    /// <summary>xsd:dateTime.</summary>
    public const string XsdDateTime = Xsd + "dateTime";

    /// <summary>xsd:hexBinary.</summary>
    public const string XsdHexBinary = Xsd + "hexBinary";
}
