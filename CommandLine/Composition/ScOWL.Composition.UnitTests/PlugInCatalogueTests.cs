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
    public void Databases_Names_AreUniqueAndDescribed()
    {
        Assert.IsNotEmpty(DatabaseCatalogue.All);
        Assert.AreEqual(DatabaseCatalogue.All.Count, DatabaseCatalogue.All.Select(provider => provider.Name).Distinct().Count());
        Assert.IsTrue(DatabaseCatalogue.All.All(provider => !string.IsNullOrWhiteSpace(provider.Description)));
    }
}
