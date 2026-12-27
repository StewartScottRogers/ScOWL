namespace ScOWL.Rdf;

[TestClass]
public sealed class RdfTermTests
{
    [TestMethod]
    public void ToString_WritesTermsAsPeopleKnowThem()
    {
        Assert.AreEqual("<http://example.com/a>", new Iri("http://example.com/a").ToString());
        Assert.AreEqual("_:b", new BlankNode("b").ToString());
        Assert.AreEqual("\"text\"", new Literal("text").ToString());
    }

    [TestMethod]
    public void Literal_WithoutADatatype_IsAString()
    {
        Assert.AreEqual(new Literal("a", Vocabulary.XsdString), new Literal("a"));
        Assert.AreNotEqual(new Literal("a", Vocabulary.XsdInteger), new Literal("a"));
    }
}
