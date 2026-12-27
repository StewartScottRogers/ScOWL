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
    public void Databases_Names_AreUniqueAndDescribed()
    {
        Assert.IsNotEmpty(DatabaseCatalogue.All);
        Assert.AreEqual(DatabaseCatalogue.All.Count, DatabaseCatalogue.All.Select(provider => provider.Name).Distinct().Count());
        Assert.IsTrue(DatabaseCatalogue.All.All(provider => !string.IsNullOrWhiteSpace(provider.Description)));
    }
}
