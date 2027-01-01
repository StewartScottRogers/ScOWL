using ScOWL.Formats.Turtle;
using ScOWL.Foundation;

namespace ScOWL.Ontology;

[TestClass]
public sealed class OntologyTests
{
    private const string Example = "http://example.com/";

    [TestMethod]
    public void Build_EquivalentClassesAndProperties_AreKindsOfEachOther()
    {
        OntologyModel model = OntologyModel.Build(OntologyText.Merge("ex:Shop owl:equivalentClass ex:Store . ex:title owl:equivalentProperty ex:name ."));

        CollectionAssert.AreEqual(new[] { Example + "Store" }, model.Classes.Single(item => item.Iri == Example + "Shop").Parents.ToArray());
        CollectionAssert.AreEqual(new[] { Example + "Shop" }, model.Classes.Single(item => item.Iri == Example + "Store").Parents.ToArray());
        CollectionAssert.AreEqual(new[] { Example + "Store", Example + "Shop" }, model.ClassAndKindsOf(Example + "Store").ToArray());
        CollectionAssert.AreEqual(new[] { Example + "name", Example + "title" }, model.PropertyAndKindsOf(Example + "name").ToArray());
    }

    [TestMethod]
    public void Build_InverseProperties_AreReadBackwardsFromEitherSide()
    {
        OntologyModel model = OntologyModel.Build(OntologyText.Merge("ex:owns owl:inverseOf ex:owner . ex:founder rdfs:subPropertyOf ex:owner ."));

        CollectionAssert.AreEqual(
            new PropertyDirection[] { new(Example + "owns", false), new(Example + "owner", true), new(Example + "founder", true) },
            model.PropertyStatementsOf(Example + "owns").ToArray());
        CollectionAssert.AreEqual(
            new PropertyDirection[] { new(Example + "owner", false), new(Example + "founder", false), new(Example + "owns", true) },
            model.PropertyStatementsOf(Example + "owner").ToArray());
        Assert.HasCount(3, model.Properties);
    }

    [TestMethod]
    public void Build_PropertyThatIsItsOwnInverse_IsReadBothWays()
    {
        OntologyModel model = OntologyModel.Build(OntologyText.Merge("ex:near owl:inverseOf ex:near ."));

        CollectionAssert.AreEqual(
            new PropertyDirection[] { new(Example + "near", false), new(Example + "near", true) },
            model.PropertyStatementsOf(Example + "near").ToArray());
    }

    [TestMethod]
    public void DomainsAndRanges_ListsEachNamedThingOnce()
    {
        OntologyModel model = OntologyModel.Build(OntologyText.Merge("ex:p rdfs:domain ex:B ; rdfs:range ex:A . ex:q rdfs:domain ex:A ; rdfs:range [ a owl:Class ] ."));

        CollectionAssert.AreEqual(new[] { Example + "A", Example + "B" }, model.DomainsAndRanges().ToArray());
    }

    [TestMethod]
    public void Build_ClassDescribedInTwoFiles_IsOneClass()
    {
        string first = "ex:Store a owl:Class ; rdfs:subClassOf ex:Party .";
        string second = "ex:Store rdfs:label \"Shop\"@en , \"Laden\"@de ; rdfs:comment \"Sells.\" .";

        OntologyModel model = OntologyModel.Build(OntologyText.Merge(first, second));
        OntologyModel reversed = OntologyModel.Build(OntologyText.Merge(second, first));

        OntologyClass store = model.Classes.Single(item => item.Iri == Example + "Store");
        Assert.AreEqual("Shop", store.Label);
        Assert.AreEqual("Sells.", store.Comment);
        CollectionAssert.AreEqual(model.Classes.Select(item => item.Label).ToArray(), reversed.Classes.Select(item => item.Label).ToArray());
    }

    [TestMethod]
    public void Merge_SameBlankNodeLabelInTwoFiles_StaysTwoNodes()
    {
        OntologyGraph graph = OntologyText.Merge("_:x ex:p 1 .", "_:x ex:p 2 .");

        Assert.AreEqual(2, graph.With(Example + "p").Select(sourced => sourced.Triple.Subject).Distinct().Count());
    }

    [TestMethod]
    public void Merge_SameStatementInTwoFiles_CountsOnce()
    {
        Assert.HasCount(1, OntologyText.Merge("ex:a ex:p 1 .", "ex:a ex:p 1 .").With(Example + "p"));
    }

    [TestMethod]
    public void Build_PropertyOfTwoKinds_NamesBothFiles()
    {
        OntologyGraph graph = OntologyText.Merge("ex:p a owl:ObjectProperty .", "ex:p a owl:DatatypeProperty .");

        OntologyConflictException exception = Assert.ThrowsExactly<OntologyConflictException>(() => OntologyModel.Build(graph));

        Assert.Contains("1.ttl line 1", exception.Message);
        Assert.Contains("2.ttl line 1", exception.Message);
    }

    [TestMethod]
    public void KindsAndParents_FollowEveryLevelAndSurviveCircles()
    {
        OntologyModel model = OntologyModel.Build(OntologyText.Merge(
            "ex:C rdfs:subClassOf ex:B . ex:B rdfs:subClassOf ex:A . ex:A rdfs:subClassOf ex:C . ex:q rdfs:subPropertyOf ex:p ."));

        CollectionAssert.AreEqual(new[] { Example + "A", Example + "B", Example + "C" }, model.ClassAndKindsOf(Example + "A").ToArray());
        CollectionAssert.AreEqual(new[] { Example + "C", Example + "B", Example + "A" }, model.ClassAndParentsOf(Example + "C").ToArray());
        CollectionAssert.AreEqual(new[] { Example + "p", Example + "q" }, model.PropertyAndKindsOf(Example + "p").ToArray());
    }

    [TestMethod]
    public void NameOf_WithoutALabel_IsTheLastPart()
    {
        OntologyModel model = OntologyModel.Build(OntologyText.Merge("ex:p a owl:DatatypeProperty ; rdfs:label \"size\" ."));

        Assert.AreEqual("size", model.NameOf(Example + "p"));
        Assert.AreEqual("string", model.NameOf("http://www.w3.org/2001/XMLSchema#string"));
    }

    [TestMethod]
    public void Load_UnknownFormat_ListsTheSupportedOnes()
    {
        OntologySource source = new("notes.docx", "http://base.example/", () => TextReader.Null);

        ScOWLException exception = Assert.ThrowsExactly<ScOWLException>(() => OntologyGraph.Load([source], [new TurtleReader()]));

        Assert.Contains("no reader for '.docx' files. Supported formats: Turtle (.ttl)", exception.Message);
    }
}
