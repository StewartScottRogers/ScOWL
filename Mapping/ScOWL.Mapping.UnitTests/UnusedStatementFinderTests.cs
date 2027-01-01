using ScOWL.Ontology;

namespace ScOWL.Mapping;

[TestClass]
public sealed class UnusedStatementFinderTests
{
    private const string Shop = """
        ex:Store a owl:Class ; rdfs:label "Store" ; rdfs:subClassOf ex:Party .
        ex:name a owl:DatatypeProperty ; rdfs:domain ex:Party ; rdfs:range xsd:string .
        ex:owner a owl:ObjectProperty ; rdfs:domain ex:Party ; rdfs:range ex:Person .
        ex:S rr:logicalTable [ rr:tableName "Store" ] ; rr:subjectMap [ rr:template "s:/{ID}" ; rr:class ex:Store ] ;
            rr:predicateObjectMap [ rr:predicate ex:name ; rr:objectMap [ rr:column "Name" ] ] ;
            rr:predicateObjectMap [ rr:predicate ex:owner ; rr:objectMap [ rr:template "p:/{Owner}" ] ] .
        ex:P rr:logicalTable [ rr:tableName "Person" ] ; rr:subjectMap [ rr:template "p:/{PID}" ; rr:class ex:Person ] .
        """;

    [TestMethod]
    [DataRow("ex:Shop owl:equivalentClass [ a owl:Class ] .", "owl:equivalentClass", "ex:Shop")]
    [DataRow("ex:Shop owl:equivalentClass owl:Thing .", "owl:equivalentClass", "ex:Shop")]
    [DataRow("ex:Store rdfs:subClassOf [ a owl:Restriction ; owl:onProperty ex:name ; owl:hasValue 1 ] .", "owl:Restriction", "ex:Store")]
    [DataRow("ex:Any owl:unionOf ( ex:Store ex:Person ) .", "owl:unionOf", "ex:Any")]
    [DataRow("ex:Any owl:disjointUnionOf ( ex:Store ex:Person ) .", "owl:disjointUnionOf", "ex:Any")]
    [DataRow("ex:Any rdfs:subClassOf [ owl:intersectionOf ( ex:Store ex:Person ) ] .", "owl:intersectionOf", "ex:Any")]
    [DataRow("ex:Any owl:oneOf ( <s:/1> ) .", "owl:oneOf", "ex:Any")]
    [DataRow("ex:title owl:equivalentProperty [ a owl:DatatypeProperty ] .", "owl:equivalentProperty", "ex:title")]
    [DataRow("ex:owns owl:inverseOf [ a owl:ObjectProperty ] .", "owl:inverseOf", "ex:owns")]
    [DataRow("ex:named owl:inverseOf ex:name .", "owl:inverseOf", "ex:named")]
    [DataRow("ex:boss owl:propertyChainAxiom ( ex:owner ex:owner ) .", "owl:propertyChainAxiom", "ex:boss")]
    [DataRow("ex:Store owl:hasKey ( ex:name ) .", "owl:hasKey", "ex:Store")]
    [DataRow("<s:/1> owl:sameAs <s:/2> .", "owl:sameAs", "<s:/1>")]
    [DataRow("ex:owner a owl:SymmetricProperty .", "owl:SymmetricProperty", "ex:owner")]
    [DataRow("ex:owner a owl:TransitiveProperty .", "owl:TransitiveProperty", "ex:owner")]
    [DataRow("ex:owner a owl:ReflexiveProperty .", "owl:ReflexiveProperty", "ex:owner")]
    [DataRow("<s:/9> a ex:Store .", "facts about single things", "<s:/9>")]
    [DataRow("<s:/9> ex:name \"Nine\" .", "facts about single things", "<s:/9>")]
    [DataRow("[] ex:name \"Nine\" .", "facts about single things", "something without a name")]
    [DataRow("ex:Shops a owl:Ontology ; owl:imports ex:Others .", "owl:imports", "ex:Shops")]
    public void Find_StatementThatIsNotUsed_IsNamedWithItsPlace(string statement, string kind, string about)
    {
        UnusedStatements found = Find(Shop, statement).Single();

        Assert.Contains(kind, found.Kind);
        Assert.AreEqual(about.Replace("ex:", "<http://example.com/", StringComparison.Ordinal) + (about.StartsWith("ex:", StringComparison.Ordinal) ? ">" : string.Empty), found.FirstAbout);
        Assert.AreEqual("2.ttl line 1", found.FirstOrigin);
        Assert.AreEqual(1, found.Count);
        Assert.Contains(found.Kind, found.Message);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("ex:Shop owl:equivalentClass ex:Store .")]
    [DataRow("ex:title owl:equivalentProperty ex:name .")]
    [DataRow("ex:owns owl:inverseOf ex:owner .")]
    [DataRow("ex:owner rdfs:domain ex:Owned ; rdfs:range ex:Rich .")]
    [DataRow("ex:owner rdfs:subPropertyOf ex:linked . ex:linked rdfs:domain ex:Linked .")]
    [DataRow("ex:Store owl:disjointWith ex:Person . <s:/1> owl:differentFrom <s:/2> .")]
    [DataRow("ex:owner a owl:FunctionalProperty , owl:AsymmetricProperty .")]
    [DataRow("ex:Shops a owl:Ontology ; owl:imports ex:Others . ex:Others a owl:Ontology .")]
    [DataRow("ex:note a owl:AnnotationProperty ; rdfs:subPropertyOf rdfs:comment . ex:Store ex:note \"Sells.\" .")]
    [DataRow("ex:Size a rdfs:Datatype ; owl:oneOf ( 1 2 ) .")]
    [DataRow("ex:lost a owl:ObjectProperty ; rdfs:domain ex:Lost ; rdfs:range ex:Found .")]
    [DataRow("ex:owner rdfs:domain owl:Thing ; rdfs:range owl:Thing .")]
    public void Find_StatementThatAddsNothingToAnAnswer_GivesNoWarning(string statement) =>
        Assert.IsEmpty(Find(Shop, statement));

    [TestMethod]
    public void Find_ManyStatementsOfOneKind_AreOneItem()
    {
        UnusedStatements found = Find(Shop, "<s:/8> a ex:Store .", "<s:/9> a ex:Store ; ex:name \"Nine\" .").Single();

        Assert.AreEqual(3, found.Count);
        Assert.AreEqual("<s:/8>", found.FirstAbout);
    }

    [TestMethod]
    public void Find_RangeOfAValueThatIsTheSameInEveryRow_GivesNoWarning()
    {
        const string Country = """
            ex:country a owl:ObjectProperty ; rdfs:range ex:Country .
            ex:S rr:predicateObjectMap [ rr:predicate ex:country ; rr:object ex:Norway ] .
            """;

        Assert.IsEmpty(Find(Shop, Country));
    }

    private static IReadOnlyList<UnusedStatements> Find(params string[] files)
    {
        OntologyGraph graph = OntologyText.Merge(files);
        return new UnusedStatementFinder(graph, OntologyModel.Build(graph), R2rmlReader.Read(graph)).Find();
    }
}
