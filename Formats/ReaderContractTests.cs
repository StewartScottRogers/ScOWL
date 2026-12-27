using ScOWL.Rdf;

namespace ScOWL.Formats;

/// <summary>
/// What every reader must do. A reader's test project links this file and adds a class that derives from it.
/// The derived class says the same things in its own format, so one format can never mean something else than another.
/// </summary>
public abstract class ReaderContractTests
{
    private const string Example = "http://example.com/";

    /// <summary>Gets the reader.</summary>
    protected abstract IRdfReader Reader { get; }

    /// <summary>
    /// Gets a file that says: ex:Store is an owl:Class, with the English label "Käse &amp; Co", an ex:size of the
    /// integer 5, an ex:near that is the relative IRI <c>#here</c>, and an ex:owner without a name whose ex:name is "Ann".
    /// </summary>
    protected abstract string StoreFile { get; }

    /// <summary>Gets a file that is broken on line 2.</summary>
    protected abstract string FileBrokenOnLine2 { get; }

    [TestMethod]
    public void Read_StoreFile_GivesTheAgreedStatements()
    {
        Triple[] triples = Read(StoreFile);

        Iri store = new(Example + "Store");
        Assert.HasCount(6, triples);
        Assert.AreEqual(new Iri(Vocabulary.OwlClass), ValueOf(triples, store, Vocabulary.RdfType));
        Assert.AreEqual(new Literal("Käse & Co", Vocabulary.RdfLangString, "en"), ValueOf(triples, store, Vocabulary.RdfsLabel));
        Assert.AreEqual(new Literal("5", Vocabulary.XsdInteger), ValueOf(triples, store, Example + "size"));
        Assert.AreEqual(new Iri("http://base.example/file#here"), ValueOf(triples, store, Example + "near"));
        RdfTerm owner = ValueOf(triples, store, Example + "owner");
        Assert.IsInstanceOfType<BlankNode>(owner);
        Assert.AreEqual(new Literal("Ann"), ValueOf(triples, owner, Example + "name"));
    }

    [TestMethod]
    public void Read_BrokenFile_NamesTheFileAndLine()
    {
        RdfFormatException exception = Assert.ThrowsExactly<RdfFormatException>(() => Read(FileBrokenOnLine2));

        Assert.AreEqual(2, exception.Line);
        Assert.Contains("broken.file(2,", exception.Message);
    }

    [TestMethod]
    public void Read_ManyFilesAtOnce_DoNotDisturbEachOther()
    {
        int expected = Read(StoreFile).Length;

        int[] counts = new int[50];
        Parallel.For(0, counts.Length, index => counts[index] = Read(StoreFile).Length);

        Assert.IsTrue(counts.All(count => count == expected));
    }

    [TestMethod]
    public void NameAndFileExtensions_AreUsable()
    {
        Assert.IsFalse(string.IsNullOrWhiteSpace(Reader.Name));
        Assert.IsNotEmpty(Reader.FileExtensions);
        Assert.IsTrue(Reader.FileExtensions.All(extension => extension.StartsWith('.') && extension == extension.ToLowerInvariant()));
    }

    /// <summary>Reads a text to its end.</summary>
    protected Triple[] Read(string text)
    {
        using StringReader reader = new(text);
        return Reader.Read(reader, "http://base.example/file", "broken.file").ToArray();
    }

    private static RdfTerm ValueOf(Triple[] triples, RdfTerm subject, string predicate) =>
        triples.Single(triple => triple.Subject == subject && triple.Predicate.Value == predicate).Object;
}
