using ScOWL.Rdf;

namespace ScOWL.Query.UnitTests;

[TestClass]
public sealed class LiteralShapeTests
{
    private const string Xsd = "http://www.w3.org/2001/XMLSchema#";

    [TestMethod]
    [DataRow("boolean", 1L, "true")]
    [DataRow("boolean", "0", "0")]
    [DataRow("integer", "12  ", "12")]
    [DataRow("integer", true, "1")]
    [DataRow("integer", 5.0, "5")]
    [DataRow("decimal", 1E-7, "0.0000001")]
    [DataRow("double", "1.5E3", "1.5E3")]
    [DataRow("float", 2L, "2")]
    [DataRow("dateTime", "2026-01-02 10:00:00", "2026-01-02T10:00:00")]
    [DataRow("date", "2026-01-02", "2026-01-02")]
    [DataRow("gYear", "soon", "soon")]
    public void CreateTerm_ValueOfItsDatatype_IsWrittenAsTheDatatypeDoes(string datatype, object value, string expected) =>
        Assert.AreEqual(new Literal(expected, Xsd + datatype), new LiteralShape(Xsd + datatype, null).CreateTerm([value]));

    [TestMethod]
    [DataRow("boolean", 2L)]
    [DataRow("integer", "Apple")]
    [DataRow("integer", 1.5)]
    [DataRow("decimal", "1,5")]
    [DataRow("dateTime", "2026-01-02")]
    [DataRow("date", "2026-13-02")]
    [DataRow("double", true)]
    public void CreateTerm_ValueThatIsNoneOfItsDatatype_IsRefused(string datatype, object value) =>
        Assert.ThrowsExactly<QuestionException>(() => new LiteralShape(Xsd + datatype, null).CreateTerm([value]));

    [TestMethod]
    public void CreateTerm_Days_BecomeDatesOnlyWhenTheyHoldNoTimeOfDay()
    {
        LiteralShape date = new(Xsd + "date", null);

        Assert.AreEqual(new Literal("2026-01-02", Xsd + "date"), date.CreateTerm([new DateTime(2026, 1, 2)]));
        Assert.ThrowsExactly<QuestionException>(() => date.CreateTerm([new DateTime(2026, 1, 2, 10, 0, 0)]));
        Assert.ThrowsExactly<QuestionException>(() => new LiteralShape(Xsd + "dateTime", null).CreateTerm([new DateOnly(2026, 1, 2)]));
    }
}
