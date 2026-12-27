namespace ScOWL.Mapping;

[TestClass]
public sealed class IriTemplateTests
{
    [TestMethod]
    [DataRow("42")]
    [DataRow("a b/c%")]
    [DataRow("Müller")]
    public void Match_FormattedIri_GivesTheValuesBack(string value)
    {
        IriTemplate template = IriTemplate.Parse("http://example.com/{A}/order/{\"B C\"}");

        string iri = template.Format([value, "7"]);

        CollectionAssert.AreEqual(new[] { value, "7" }, template.Match(iri)!.ToArray());
        CollectionAssert.AreEqual(new[] { "A", "B C" }, template.Columns.ToArray());
    }

    [TestMethod]
    public void Format_UnsafeCharacters_AreEncoded()
    {
        Assert.AreEqual("x:/a%20b%2Fc", IriTemplate.Parse("x:/{A}").Format(["a b/c"]));
    }

    [TestMethod]
    [DataRow("http://example.com/store/42")]
    [DataRow("http://example.com/customer/")]
    [DataRow("http://example.com/customer/1/2")]
    public void Match_OtherIri_IsNull(string iri)
    {
        Assert.IsNull(IriTemplate.Parse("http://example.com/customer/{ID}").Match(iri));
    }

    [TestMethod]
    [DataRow("http://example.com/customer", "needs a column in braces")]
    [DataRow("http://example.com/{ID", "needs a column in braces")]
    [DataRow("http://example.com/{}", "needs a column in braces")]
    [DataRow("http://example.com/{A}-{B}", "between its columns")]
    [DataRow("http://example.com/{A}{B}", "between its columns")]
    public void Parse_UnusableTemplate_SaysWhy(string text, string expected)
    {
        Assert.Contains(expected, Assert.ThrowsExactly<FormatException>(() => IriTemplate.Parse(text)).Message);
    }

    [TestMethod]
    public void Shapes_IgnoreColumnNamesOnly()
    {
        IriTemplate party = IriTemplate.Parse("x:/party/{ID}");

        Assert.IsTrue(party.HasSameShapeAs(IriTemplate.Parse("x:/party/{PersonID}")));
        Assert.IsFalse(party.HasSameShapeAs(IriTemplate.Parse("x:/order/{ID}")));
        Assert.IsTrue(party.NeverMeets(IriTemplate.Parse("x:/order/{ID}")));
        Assert.IsFalse(party.NeverMeets(IriTemplate.Parse("x:/{ID}")));
    }
}
