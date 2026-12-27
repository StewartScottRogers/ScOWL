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
