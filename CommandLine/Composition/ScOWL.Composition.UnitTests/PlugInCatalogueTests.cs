using ScOWL.Ontology;

namespace ScOWL.Composition;

[TestClass]
public sealed class PlugInCatalogueTests
{
    [TestMethod]
    public void Readers_FileExtensions_BelongToOneFormatEach()
    {
        string[] extensions = ReaderCatalogue.All.SelectMany(reader => reader.FileExtensions).ToArray();

        Assert.IsNotEmpty(extensions);
        Assert.AreEqual(extensions.Length, extensions.Distinct().Count());
    }

    [TestMethod]
    public void Readers_FilesOfDifferentFormats_BecomeOneOntology()
    {
        OntologySource turtle = new("a.ttl", "http://base.example/", () => new StringReader(
            "<http://example.com/Store> a <http://www.w3.org/2002/07/owl#Class> ; <http://www.w3.org/2000/01/rdf-schema#label> \"Shop\" ."));
        OntologySource xml = new("b.owl", "http://base.example/", () => new StringReader("""
            <owl:Class xmlns:owl="http://www.w3.org/2002/07/owl#" xmlns:rdfs="http://www.w3.org/2000/01/rdf-schema#"
                       xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#" rdf:about="http://example.com/Store" rdfs:comment="Sells." />
            """));

        OntologyClass store = OntologyModel.Build(OntologyGraph.Load([turtle, xml], ReaderCatalogue.All)).Classes.Single();

        Assert.AreEqual(("Shop", "Sells."), (store.Label, store.Comment));
    }

    [TestMethod]
    public void Readers_TurtleAndOwlXml_BecomeOneOntology()
    {
        OntologySource turtle = new("a.ttl", "http://base.example/", () => new StringReader("""
            @prefix ex: <http://example.com/> . @prefix owl: <http://www.w3.org/2002/07/owl#> .
            @prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .
            ex:Party a owl:Class ; rdfs:label "Party" .
            ex:Store a owl:Class ; rdfs:label "Shop" .
            """));
        OntologySource owlXml = new("b.owx", "http://base.example/", () => new StringReader("""
            <Ontology xmlns="http://www.w3.org/2002/07/owl#" ontologyIRI="http://example.com/sales">
              <Prefix name="ex" IRI="http://example.com/"/>
              <Declaration><ObjectProperty abbreviatedIRI="ex:buyer"/></Declaration>
              <SubClassOf><Class abbreviatedIRI="ex:Store"/><Class IRI="http://example.com/Party"/></SubClassOf>
              <ObjectPropertyRange><ObjectProperty abbreviatedIRI="ex:buyer"/><Class abbreviatedIRI="ex:Party"/></ObjectPropertyRange>
              <AnnotationAssertion><AnnotationProperty abbreviatedIRI="rdfs:comment"/><AbbreviatedIRI>ex:Store</AbbreviatedIRI><Literal>Sells.</Literal></AnnotationAssertion>
            </Ontology>
            """));

        OntologyModel model = OntologyModel.Build(OntologyGraph.Load([owlXml, turtle], ReaderCatalogue.All));

        OntologyClass store = model.Classes.Single(item => item.Iri == "http://example.com/Store");
        Assert.AreEqual(("Shop", "Sells.", "http://example.com/Party"), (store.Label, store.Comment, store.Parents.Single()));
        Assert.AreEqual("http://example.com/Party", model.Properties.Single().Ranges.Single());
    }

    [TestMethod]
    public void Databases_Names_AreUniqueAndDescribed()
    {
        Assert.IsNotEmpty(DatabaseCatalogue.All);
        Assert.AreEqual(DatabaseCatalogue.All.Count, DatabaseCatalogue.All.Select(provider => provider.Name).Distinct().Count());
        Assert.IsTrue(DatabaseCatalogue.All.All(provider => !string.IsNullOrWhiteSpace(provider.Description)));
    }
}
