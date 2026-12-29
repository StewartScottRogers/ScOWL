using ScOWL.Formats.Turtle;
using ScOWL.Rdf;

namespace ScOWL.Formats.OwlXml;

[TestClass]
public sealed class OwlXmlReaderTests : ReaderContractTests
{
    private const string RootStart = """<Ontology xmlns="http://www.w3.org/2002/07/owl#">""";

    private const string TurtlePrefixes = """
        @prefix : <http://example.com/> .
        @prefix owl: <http://www.w3.org/2002/07/owl#> .
        @prefix rdf: <http://www.w3.org/1999/02/22-rdf-syntax-ns#> .
        @prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .
        @prefix xsd: <http://www.w3.org/2001/XMLSchema#> .

        """;

    protected override IRdfReader Reader { get; } = new OwlXmlReader();

    protected override string StoreFile => """
        <?xml version="1.0"?>
        <!DOCTYPE Ontology [ <!ENTITY xsd "http://www.w3.org/2001/XMLSchema#"> ]>
        <Ontology xmlns="http://www.w3.org/2002/07/owl#">
          <!-- a comment -->
          <Prefix name="ex" IRI="http://example.com/"/>
          <Declaration><Class IRI="http://example.com/Store"/></Declaration>
          <AnnotationAssertion>
            <AnnotationProperty abbreviatedIRI="rdfs:label"/>
            <IRI>http://example.com/Store</IRI>
            <Literal xml:lang="EN">K&#228;se &amp; Co</Literal>
          </AnnotationAssertion>
          <DataPropertyAssertion>
            <DataProperty abbreviatedIRI="ex:size"/>
            <NamedIndividual abbreviatedIRI="ex:Store"/>
            <Literal datatypeIRI="&xsd;integer">5</Literal>
          </DataPropertyAssertion>
          <ObjectPropertyAssertion>
            <ObjectProperty abbreviatedIRI="ex:near"/>
            <NamedIndividual abbreviatedIRI="ex:Store"/>
            <NamedIndividual IRI="#here"/>
          </ObjectPropertyAssertion>
          <ObjectPropertyAssertion>
            <ObjectProperty abbreviatedIRI="ex:owner"/>
            <NamedIndividual abbreviatedIRI="ex:Store"/>
            <AnonymousIndividual nodeID="_:o"/>
          </ObjectPropertyAssertion>
          <DataPropertyAssertion>
            <DataProperty abbreviatedIRI="ex:name"/>
            <AnonymousIndividual nodeID="o"/>
            <Literal>Ann</Literal>
          </DataPropertyAssertion>
        </Ontology>
        """;

    protected override string FileBrokenOnLine2 => RootStart + "\n<Declaration></Ontology>";

    // In these, a short element such as <c A/> stands for <Class abbreviatedIRI=":A"/>. The Turtle is from the
    // W3C's "OWL 2 Mapping to RDF Graphs".
    [TestMethod]
    [DataRow("<Declaration><c A/></Declaration>", ":A a owl:Class .")]
    [DataRow("<Declaration><t A/></Declaration>", ":A a rdfs:Datatype .")]
    [DataRow("<Declaration><o p/></Declaration>", ":p a owl:ObjectProperty .")]
    [DataRow("<Declaration><d p/></Declaration>", ":p a owl:DatatypeProperty .")]
    [DataRow("<Declaration><a p/></Declaration>", ":p a owl:AnnotationProperty .")]
    [DataRow("<Declaration><i x/></Declaration>", ":x a owl:NamedIndividual .")]
    [DataRow("<SubClassOf><c A/><c B/></SubClassOf>", ":A rdfs:subClassOf :B .")]
    [DataRow("<EquivalentClasses><c A/><c B/><c C/></EquivalentClasses>", ":A owl:equivalentClass :B . :B owl:equivalentClass :C .")]
    [DataRow("<DisjointClasses><c A/><c B/></DisjointClasses>", ":A owl:disjointWith :B .")]
    [DataRow("<DisjointClasses><c A/><c B/><c C/></DisjointClasses>", "[] a owl:AllDisjointClasses ; owl:members (:A :B :C) .")]
    [DataRow("<DisjointUnion><c A/><c B/><c C/></DisjointUnion>", ":A owl:disjointUnionOf (:B :C) .")]
    [DataRow("<HasKey><c A/><o p/><d q/></HasKey>", ":A owl:hasKey (:p :q) .")]
    [DataRow("<DatatypeDefinition><t A/><t B/></DatatypeDefinition>", ":A owl:equivalentClass :B .")]
    [DataRow("<SubObjectPropertyOf><o p/><o q/></SubObjectPropertyOf>", ":p rdfs:subPropertyOf :q .")]
    [DataRow("<SubObjectPropertyOf><ObjectPropertyChain><o p/><o q/></ObjectPropertyChain><o r/></SubObjectPropertyOf>", ":r owl:propertyChainAxiom (:p :q) .")]
    [DataRow("<EquivalentObjectProperties><o p/><o q/></EquivalentObjectProperties>", ":p owl:equivalentProperty :q .")]
    [DataRow("<DisjointObjectProperties><o p/><o q/></DisjointObjectProperties>", ":p owl:propertyDisjointWith :q .")]
    [DataRow("<DisjointObjectProperties><o p/><o q/><o r/></DisjointObjectProperties>", "[] a owl:AllDisjointProperties ; owl:members (:p :q :r) .")]
    [DataRow("<InverseObjectProperties><o p/><o q/></InverseObjectProperties>", ":p owl:inverseOf :q .")]
    [DataRow("<ObjectPropertyDomain><o p/><c A/></ObjectPropertyDomain>", ":p rdfs:domain :A .")]
    [DataRow("<ObjectPropertyRange><o p/><c A/></ObjectPropertyRange>", ":p rdfs:range :A .")]
    [DataRow("<FunctionalObjectProperty><o p/></FunctionalObjectProperty>", ":p a owl:FunctionalProperty .")]
    [DataRow("<InverseFunctionalObjectProperty><o p/></InverseFunctionalObjectProperty>", ":p a owl:InverseFunctionalProperty .")]
    [DataRow("<ReflexiveObjectProperty><o p/></ReflexiveObjectProperty>", ":p a owl:ReflexiveProperty .")]
    [DataRow("<IrreflexiveObjectProperty><o p/></IrreflexiveObjectProperty>", ":p a owl:IrreflexiveProperty .")]
    [DataRow("<SymmetricObjectProperty><o p/></SymmetricObjectProperty>", ":p a owl:SymmetricProperty .")]
    [DataRow("<AsymmetricObjectProperty><o p/></AsymmetricObjectProperty>", ":p a owl:AsymmetricProperty .")]
    [DataRow("<TransitiveObjectProperty><o p/></TransitiveObjectProperty>", ":p a owl:TransitiveProperty .")]
    [DataRow("<SubDataPropertyOf><d p/><d q/></SubDataPropertyOf>", ":p rdfs:subPropertyOf :q .")]
    [DataRow("<EquivalentDataProperties><d p/><d q/></EquivalentDataProperties>", ":p owl:equivalentProperty :q .")]
    [DataRow("<DisjointDataProperties><d p/><d q/></DisjointDataProperties>", ":p owl:propertyDisjointWith :q .")]
    [DataRow("<DataPropertyDomain><d p/><c A/></DataPropertyDomain>", ":p rdfs:domain :A .")]
    [DataRow("<DataPropertyRange><d p/><Datatype abbreviatedIRI='xsd:date'/></DataPropertyRange>", ":p rdfs:range xsd:date .")]
    [DataRow("<FunctionalDataProperty><d p/></FunctionalDataProperty>", ":p a owl:FunctionalProperty .")]
    [DataRow("<SameIndividual><i x/><i y/></SameIndividual>", ":x owl:sameAs :y .")]
    [DataRow("<DifferentIndividuals><i x/><i y/></DifferentIndividuals>", ":x owl:differentFrom :y .")]
    [DataRow("<DifferentIndividuals><i x/><i y/><i z/></DifferentIndividuals>", "[] a owl:AllDifferent ; owl:members (:x :y :z) .")]
    [DataRow("<ClassAssertion><c A/><i x/></ClassAssertion>", ":x a :A .")]
    [DataRow("<ObjectPropertyAssertion><o p/><i x/><i y/></ObjectPropertyAssertion>", ":x :p :y .")]
    [DataRow("<ObjectPropertyAssertion><ObjectInverseOf><o p/></ObjectInverseOf><i x/><i y/></ObjectPropertyAssertion>", ":y :p :x .")]
    [DataRow("<DataPropertyAssertion><d p/><i x/><Literal>v</Literal></DataPropertyAssertion>", ":x :p 'v' .")]
    [DataRow(
        "<NegativeObjectPropertyAssertion><o p/><i x/><i y/></NegativeObjectPropertyAssertion>",
        "[] a owl:NegativePropertyAssertion ; owl:sourceIndividual :x ; owl:assertionProperty :p ; owl:targetIndividual :y .")]
    [DataRow(
        "<NegativeDataPropertyAssertion><d p/><i x/><Literal>v</Literal></NegativeDataPropertyAssertion>",
        "[] a owl:NegativePropertyAssertion ; owl:sourceIndividual :x ; owl:assertionProperty :p ; owl:targetValue 'v' .")]
    [DataRow("<AnnotationAssertion><a p/><AbbreviatedIRI>:x</AbbreviatedIRI><IRI>http://example.com/y</IRI></AnnotationAssertion>", ":x :p :y .")]
    [DataRow("<AnnotationAssertion><a p/><AnonymousIndividual nodeID='n'/><Literal>v</Literal></AnnotationAssertion>", "[] :p 'v' .")]
    [DataRow("<SubAnnotationPropertyOf><a p/><a q/></SubAnnotationPropertyOf>", ":p rdfs:subPropertyOf :q .")]
    [DataRow("<AnnotationPropertyDomain><a p/><AbbreviatedIRI>:A</AbbreviatedIRI></AnnotationPropertyDomain>", ":p rdfs:domain :A .")]
    [DataRow("<AnnotationPropertyRange><a p/><IRI>http://example.com/A</IRI></AnnotationPropertyRange>", ":p rdfs:range :A .")]
    public void Read_Axiom_MeansTheSameAsInTurtle(string owlXml, string turtle)
    {
        AssertSame(owlXml, turtle);
    }

    [TestMethod]
    [DataRow("<ObjectIntersectionOf><c B/><c C/></ObjectIntersectionOf>", "a owl:Class ; owl:intersectionOf (:B :C)")]
    [DataRow("<ObjectUnionOf><c B/><c C/></ObjectUnionOf>", "a owl:Class ; owl:unionOf (:B :C)")]
    [DataRow("<ObjectComplementOf><c B/></ObjectComplementOf>", "a owl:Class ; owl:complementOf :B")]
    [DataRow("<ObjectOneOf><i x/></ObjectOneOf>", "a owl:Class ; owl:oneOf (:x)")]
    [DataRow("<ObjectSomeValuesFrom><o p/><c B/></ObjectSomeValuesFrom>", "a owl:Restriction ; owl:onProperty :p ; owl:someValuesFrom :B")]
    [DataRow(
        "<ObjectAllValuesFrom><ObjectInverseOf><o p/></ObjectInverseOf><c B/></ObjectAllValuesFrom>",
        "a owl:Restriction ; owl:onProperty [ owl:inverseOf :p ] ; owl:allValuesFrom :B")]
    [DataRow("<ObjectHasValue><o p/><i x/></ObjectHasValue>", "a owl:Restriction ; owl:onProperty :p ; owl:hasValue :x")]
    [DataRow("<ObjectHasSelf><o p/></ObjectHasSelf>", "a owl:Restriction ; owl:onProperty :p ; owl:hasSelf true")]
    [DataRow(
        "<ObjectMinCardinality cardinality='2'><o p/></ObjectMinCardinality>",
        "a owl:Restriction ; owl:onProperty :p ; owl:minCardinality '2'^^xsd:nonNegativeInteger")]
    [DataRow(
        "<ObjectMinCardinality cardinality='2'><o p/><c B/></ObjectMinCardinality>",
        "a owl:Restriction ; owl:onProperty :p ; owl:minQualifiedCardinality '2'^^xsd:nonNegativeInteger ; owl:onClass :B")]
    [DataRow(
        "<ObjectMaxCardinality cardinality='2'><o p/></ObjectMaxCardinality>",
        "a owl:Restriction ; owl:onProperty :p ; owl:maxCardinality '2'^^xsd:nonNegativeInteger")]
    [DataRow(
        "<ObjectMaxCardinality cardinality='2'><o p/><c B/></ObjectMaxCardinality>",
        "a owl:Restriction ; owl:onProperty :p ; owl:maxQualifiedCardinality '2'^^xsd:nonNegativeInteger ; owl:onClass :B")]
    [DataRow(
        "<ObjectExactCardinality cardinality='2'><o p/></ObjectExactCardinality>",
        "a owl:Restriction ; owl:onProperty :p ; owl:cardinality '2'^^xsd:nonNegativeInteger")]
    [DataRow(
        "<ObjectExactCardinality cardinality='2'><o p/><c B/></ObjectExactCardinality>",
        "a owl:Restriction ; owl:onProperty :p ; owl:qualifiedCardinality '2'^^xsd:nonNegativeInteger ; owl:onClass :B")]
    [DataRow("<DataSomeValuesFrom><d p/><t B/></DataSomeValuesFrom>", "a owl:Restriction ; owl:onProperty :p ; owl:someValuesFrom :B")]
    [DataRow("<DataAllValuesFrom><d p/><d q/><t B/></DataAllValuesFrom>", "a owl:Restriction ; owl:onProperties (:p :q) ; owl:allValuesFrom :B")]
    [DataRow("<DataHasValue><d p/><Literal>v</Literal></DataHasValue>", "a owl:Restriction ; owl:onProperty :p ; owl:hasValue 'v'")]
    [DataRow(
        "<DataMinCardinality cardinality='0'><d p/></DataMinCardinality>",
        "a owl:Restriction ; owl:onProperty :p ; owl:minCardinality '0'^^xsd:nonNegativeInteger")]
    [DataRow(
        "<DataMaxCardinality cardinality='1'><d p/><t B/></DataMaxCardinality>",
        "a owl:Restriction ; owl:onProperty :p ; owl:maxQualifiedCardinality '1'^^xsd:nonNegativeInteger ; owl:onDataRange :B")]
    [DataRow(
        "<DataExactCardinality cardinality='1'><d p/></DataExactCardinality>",
        "a owl:Restriction ; owl:onProperty :p ; owl:cardinality '1'^^xsd:nonNegativeInteger")]
    [DataRow(
        "<ObjectUnionOf><c B/><ObjectComplementOf><ObjectOneOf><i x/><i y/></ObjectOneOf></ObjectComplementOf></ObjectUnionOf>",
        "a owl:Class ; owl:unionOf (:B [ a owl:Class ; owl:complementOf [ a owl:Class ; owl:oneOf (:x :y) ] ])")]
    public void Read_ClassWithoutAName_MeansTheSameAsInTurtle(string owlXml, string turtle)
    {
        AssertSame($"<SubClassOf><c A/>{owlXml}</SubClassOf>", $":A rdfs:subClassOf [ {turtle} ] .");
    }

    [TestMethod]
    [DataRow("<DataIntersectionOf><t B/><t C/></DataIntersectionOf>", "owl:intersectionOf (:B :C)")]
    [DataRow("<DataUnionOf><t B/><t C/></DataUnionOf>", "owl:unionOf (:B :C)")]
    [DataRow("<DataComplementOf><t B/></DataComplementOf>", "owl:datatypeComplementOf :B")]
    [DataRow("<DataOneOf><Literal>v</Literal><Literal>w</Literal></DataOneOf>", "owl:oneOf ('v' 'w')")]
    [DataRow(
        "<DatatypeRestriction><t B/><FacetRestriction facet='http://www.w3.org/2001/XMLSchema#minInclusive'><Literal>1</Literal></FacetRestriction></DatatypeRestriction>",
        "owl:onDatatype :B ; owl:withRestrictions ([ xsd:minInclusive '1' ])")]
    public void Read_DatatypeWithoutAName_MeansTheSameAsInTurtle(string owlXml, string turtle)
    {
        AssertSame($"<DataPropertyRange><d p/>{owlXml}</DataPropertyRange>", $":p rdfs:range [ a rdfs:Datatype ; {turtle} ] .");
    }

    [TestMethod]
    public void Read_AnnotatedAxiom_KeepsTheAnnotationAndItsOwnAnnotation()
    {
        AssertSame(
            """
            <SubClassOf>
              <Annotation><Annotation><a q/><Literal>w</Literal></Annotation><a p/><Literal>v</Literal></Annotation>
              <c A/><c B/>
            </SubClassOf>
            """,
            """
            :A rdfs:subClassOf :B .
            _:axiom a owl:Axiom ; owl:annotatedSource :A ; owl:annotatedProperty rdfs:subClassOf ; owl:annotatedTarget :B ; :p "v" .
            [] a owl:Annotation ; owl:annotatedSource _:axiom ; owl:annotatedProperty :p ; owl:annotatedTarget "v" ; :q "w" .
            """);
    }

    [TestMethod]
    public void Read_AnnotatedAxiomWithANodeOfItsOwn_AnnotatesThatNode()
    {
        AssertSame(
            "<DisjointClasses><Annotation><a p/><Literal>v</Literal></Annotation><c A/><c B/><c C/></DisjointClasses>",
            "[] a owl:AllDisjointClasses ; owl:members (:A :B :C) ; :p 'v' .");
    }

    [TestMethod]
    public void Read_OntologyHeader_IsKept()
    {
        string file = """
            <Ontology xmlns="http://www.w3.org/2002/07/owl#" xml:base="http://example.com/o" ontologyIRI="http://example.com/o" versionIRI="http://example.com/o/1"
                      xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:schemaLocation="http://www.w3.org/2002/07/owl# owl2-xml.xsd">
              <Import>http://example.com/other</Import>
              <Annotation><AnnotationProperty abbreviatedIRI="rdfs:comment"/><Literal>v</Literal></Annotation>
              <Declaration><Class IRI="#A"/></Declaration>
            </Ontology>
            """;

        AssertSameStatements(
            Read(file),
            """
            :o a owl:Ontology ; owl:versionIRI <http://example.com/o/1> ; owl:imports :other ; rdfs:comment "v" .
            <http://example.com/o#A> a owl:Class .
            """);
    }

    [TestMethod]
    [DataRow("<Literal>  a b </Literal>", "'  a b '")]
    [DataRow("<Literal/>", "''")]
    [DataRow("<Literal xml:lang='de-AT'>a</Literal>", "'a'@de-at")]
    [DataRow("<Literal xml:lang='de' datatypeIRI='http://www.w3.org/1999/02/22-rdf-syntax-ns#PlainLiteral'>a</Literal>", "'a'@de")]
    [DataRow("<Literal datatypeIRI='http://www.w3.org/1999/02/22-rdf-syntax-ns#PlainLiteral'>a</Literal>", "'a'")]
    [DataRow("<Literal datatypeIRI='http://www.w3.org/2001/XMLSchema#date'>2026-01-02</Literal>", "'2026-01-02'^^xsd:date")]
    public void Read_Literal_KeepsTextLanguageAndDatatype(string owlXml, string turtle)
    {
        AssertSame($"<DataPropertyAssertion><d p/><i x/>{owlXml}</DataPropertyAssertion>", $":x :p {turtle} .");
    }

    [TestMethod]
    public void Read_LanguageOfTheFile_ReachesLiteralsUntilChanged()
    {
        Triple[] triples = Read(RootStart.Replace(">", " xml:lang='de'>") + Expand(
            "<DataPropertyAssertion><d p/><i x/><Literal>a</Literal></DataPropertyAssertion>"
            + "<DataPropertyAssertion><d p/><i x/><Literal xml:lang=''>b</Literal></DataPropertyAssertion>") + "</Ontology>");

        AssertSameStatements(triples, ":x :p 'a'@de , 'b' .");
    }

    [TestMethod]
    [DataRow("<DLSafeRule/>", "ScOWL does not know <DLSafeRule>")]
    [DataRow("<x:Class xmlns:x='http://other.example/'/>", "ScOWL does not know <Class>")]
    [DataRow("<SubClassOf><c A/><Sometimes/></SubClassOf>", "ScOWL does not know <Sometimes>")]
    [DataRow("<c A/>", "<Class> cannot stand here, inside <Ontology>")]
    [DataRow("<SubClassOf><c A/><o p/></SubClassOf>", "<ObjectProperty> cannot stand here, inside <SubClassOf>")]
    [DataRow("<SubClassOf><c A/></SubClassOf>", "<SubClassOf> needs 2 elements inside it, not 1")]
    [DataRow("<SubClassOf><c A/><c B/><c C/></SubClassOf>", "<SubClassOf> needs 2 elements inside it, not 3")]
    [DataRow("<EquivalentClasses><c A/></EquivalentClasses>", "needs at least 2 elements")]
    [DataRow("<SubClassOf>text<c A/><c B/></SubClassOf>", "text cannot stand here")]
    [DataRow("<SubClassOf kind='x'><c A/><c B/></SubClassOf>", "the attribute 'kind' cannot stand here")]
    [DataRow("<Declaration><Class/></Declaration>", "<Class> needs one of IRI and abbreviatedIRI")]
    [DataRow("<Declaration><Class IRI='#a' abbreviatedIRI=':a'/></Declaration>", "<Class> needs one of IRI and abbreviatedIRI")]
    [DataRow("<Declaration><Class IRI='a b'/></Declaration>", "'a b' is not an IRI")]
    [DataRow("<Declaration><Class abbreviatedIRI='no:a'/></Declaration>", "the prefix 'no:' is not declared")]
    [DataRow("<Declaration><Class abbreviatedIRI='a'/></Declaration>", "'a' is not a short name")]
    [DataRow("<Declaration><AnonymousIndividual nodeID='a'/></Declaration>", "<AnonymousIndividual> cannot stand here")]
    [DataRow("<ClassAssertion><c A/><AnonymousIndividual nodeID='1 2'/></ClassAssertion>", "nodeID needs a plain name")]
    [DataRow("<ClassAssertion><c A/><AnonymousIndividual/></ClassAssertion>", "needs the attribute 'nodeID'")]
    [DataRow("<SubClassOf><c A/><ObjectMinCardinality cardinality='-1'><o p/></ObjectMinCardinality></SubClassOf>", "cardinality needs a whole number")]
    [DataRow("<Prefix name='owl' IRI='http://example.com/'/>", "the prefix 'owl:' already stands for")]
    [DataRow("<AnnotationAssertion><a p/><IRI><c A/></IRI><Literal/></AnnotationAssertion>", "<Class> cannot stand here, inside <IRI>")]
    public void Read_Mistake_NamesItAndItsLine(string axiom, string expected)
    {
        RdfFormatException exception = Assert.ThrowsExactly<RdfFormatException>(() => ReadAxioms("\n\n" + axiom));

        Assert.Contains(expected, exception.Message);
        Assert.StartsWith("broken.file(3,", exception.Message);
    }

    [TestMethod]
    public void Read_VersionWithoutAName_IsRefused()
    {
        string file = "<Ontology xmlns='http://www.w3.org/2002/07/owl#' versionIRI='http://example.com/1'/>";

        Assert.Contains("needs an ontologyIRI", Assert.ThrowsExactly<RdfFormatException>(() => Read(file)).Message);
    }

    [TestMethod]
    public void Read_RdfXml_SaysWhichEndingToUse()
    {
        string file = "<rdf:RDF xmlns:rdf='http://www.w3.org/1999/02/22-rdf-syntax-ns#'/>";

        Assert.Contains(".rdf or .owl", Assert.ThrowsExactly<RdfFormatException>(() => Read(file)).Message);
    }

    [TestMethod]
    public void Read_HostileNesting_IsRefusedInsteadOfEndingTheProcess()
    {
        string nested = string.Concat(Enumerable.Repeat("<ObjectComplementOf>", 500_000)) + string.Concat(Enumerable.Repeat("</ObjectComplementOf>", 500_000));

        Assert.Contains("nested more than 400 deep", Assert.ThrowsExactly<RdfFormatException>(() => ReadAxioms(nested)).Message);
    }

    // <c A/> becomes <Class abbreviatedIRI=":A"/>, and so on.
    private static string Expand(string axioms)
    {
        (string Short, string Element)[] kinds =
            [("c", "Class"), ("t", "Datatype"), ("o", "ObjectProperty"), ("d", "DataProperty"), ("a", "AnnotationProperty"), ("i", "NamedIndividual")];
        string expanded = kinds.Aggregate(axioms, (text, kind) =>
            System.Text.RegularExpressions.Regex.Replace(text, $"<{kind.Short} (\\w+)/>", $"<{kind.Element} abbreviatedIRI=':$1'/>"));
        return "<Prefix name='' IRI='http://example.com/'/>" + expanded;
    }

    private static void AssertSameStatements(Triple[] actual, string turtle)
    {
        using StringReader text = new(TurtlePrefixes + turtle);
        Triple[] expected = new TurtleReader().Read(text, "http://base.example/file", "expected.ttl").ToArray();

        CollectionAssert.AreEqual(Describe(expected), Describe(actual));
    }

    // Writes a node without a name as everything said about it, so that its label makes no difference.
    private static string[] Describe(Triple[] triples)
    {
        return triples.Select(triple => $"{Term(triple.Subject)} {triple.Predicate} {Term(triple.Object)}").Order(StringComparer.Ordinal).ToArray();

        string Term(RdfTerm term) => term switch
        {
            BlankNode => $"[{string.Join(" ; ", triples.Where(triple => triple.Subject == term).Select(triple => $"{triple.Predicate} {Term(triple.Object)}").Order(StringComparer.Ordinal))}]",
            Literal literal => $"\"{literal.Text}\"^^{literal.Datatype}@{literal.Language}",
            _ => term.ToString(),
        };
    }

    private void AssertSame(string axioms, string turtle) => AssertSameStatements(ReadAxioms(axioms), turtle);

    private Triple[] ReadAxioms(string axioms) => Read(RootStart + Expand(axioms) + "</Ontology>");
}
