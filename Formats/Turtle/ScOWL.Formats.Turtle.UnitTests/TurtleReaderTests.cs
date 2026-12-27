using ScOWL.Rdf;

namespace ScOWL.Formats.Turtle;

[TestClass]
public sealed class TurtleReaderTests : ReaderContractTests
{
    protected override IRdfReader Reader { get; } = new TurtleReader();

    protected override string StoreFile => """
        @prefix ex: <http://example.com/> .
        PREFIX owl: <http://www.w3.org/2002/07/owl#>
        @prefix rdfs: <http://www.w3.org/2000/01/rdf-schema#> .
        ex:Store a owl:Class ; # a comment
            rdfs:label "K\u00E4se & Co"@EN ;
            ex:size 5 ;
            ex:near <#here> ;
            ex:owner [ ex:name 'Ann' ] ; .
        """;

    protected override string FileBrokenOnLine2 => "@prefix ex: <http://example.com/> .\nex:a ex:b ; ex:c .";

    [TestMethod]
    [DataRow("1", Vocabulary.XsdInteger)]
    [DataRow("-1.5", Vocabulary.XsdDecimal)]
    [DataRow("1e3", Vocabulary.XsdDouble)]
    [DataRow("true", Vocabulary.XsdBoolean)]
    public void Read_ShortValue_HasItsDatatype(string text, string datatype)
    {
        Assert.AreEqual(new Literal(text, datatype), ReadValue(text));
    }

    [TestMethod]
    [DataRow("\"a\\tb\\\"\"", "a\tb\"")]
    [DataRow("\"\"\"one\ntwo \"three\"\"\"\"", "one\ntwo \"three\"")]
    [DataRow("'\\U0001F600'", "\U0001F600")]
    [DataRow("''", "")]
    public void Read_QuotedText_KeepsItsMeaning(string written, string expected)
    {
        Assert.AreEqual(new Literal(expected), ReadValue(written));
    }

    [TestMethod]
    public void Read_Datatype_IsKept()
    {
        Assert.AreEqual(new Literal("x", "http://example.com/size"), ReadValue("\"x\"^^ex:size"));
    }

    [TestMethod]
    public void Read_List_BecomesFirstAndRest()
    {
        Triple[] triples = Read("<s:s> <p:p> ( 1 2 ) .");

        Assert.HasCount(5, triples);
        CollectionAssert.AreEquivalent(
            new[] { "1", "2" },
            triples.Where(triple => triple.Predicate.Value == Vocabulary.RdfFirst).Select(triple => ((Literal)triple.Object).Text).ToArray());
        Assert.ContainsSingle(triple => triple.Object == new Iri(Vocabulary.RdfNil), triples);
    }

    [TestMethod]
    public void Read_EmptyList_IsNil()
    {
        Assert.AreEqual(new Iri(Vocabulary.RdfNil), ReadValue("()"));
    }

    [TestMethod]
    public void Read_BracketsAsSubject_NeedNothingAfterThem()
    {
        Assert.HasCount(2, Read("[ <p:p> 1 ] . [ <p:p> 2 ] ."));
    }

    [TestMethod]
    public void Read_NameBeforeAFullStop_LeavesTheFullStopOut()
    {
        Assert.AreEqual(new Iri("http://example.com/v1.2"), ReadValue("ex:v1.2"));
    }

    [TestMethod]
    public void Read_NameWithEscapes_IsUnescaped()
    {
        Assert.AreEqual(new Iri("http://example.com/a/b"), ReadValue(@"ex:a\/b"));
    }

    [TestMethod]
    public void Read_BaseDeclaration_ChangesRelativeNames()
    {
        Triple[] triples = Read("@base <http://other.example/x/> . <a> <b> <> . BASE <http://third.example/> <c> <d> <e> .");

        Assert.AreEqual(new Iri("http://other.example/x/a"), triples[0].Subject);
        Assert.AreEqual(new Iri("http://other.example/x/"), triples[0].Object);
        Assert.AreEqual(new Iri("http://third.example/e"), triples[1].Object);
    }

    [TestMethod]
    public void Read_BlankNodeLabel_IsTheSameNodeThroughoutTheFile()
    {
        Triple[] triples = Read("_:x <p:p> 1 . _:x <p:p> 2 .");

        Assert.AreEqual(triples[0].Subject, triples[1].Subject);
    }

    [TestMethod]
    [DataRow("nope:a <p:p> 1 .", "the prefix 'nope:' is not declared")]
    [DataRow("<s:s> <p:p> 1", "expected '.', but the text ends")]
    [DataRow("<s:s> <p:p> \"open .", "no closing \"")]
    [DataRow("<s:s> <p:p> \"\\q\" .", "known escape")]
    [DataRow("<s:s> <p:p> \"\\uD800\" .", "name a character")]
    [DataRow("\"text\" <p:p> 1 .", "expected an IRI")]
    [DataRow("<s:s> <p:p> [ <p:p> 1 .", "expected ']'")]
    public void Read_Mistake_SaysWhatIsWrong(string text, string expected)
    {
        RdfFormatException exception = Assert.ThrowsExactly<RdfFormatException>(() => Read(text));

        Assert.Contains(expected, exception.Message);
    }

    [TestMethod]
    public void Read_HostileNesting_IsRefusedInsteadOfEndingTheProcess()
    {
        string text = "<s:s> <p:p> " + new string('(', 100_000);

        RdfFormatException exception = Assert.ThrowsExactly<RdfFormatException>(() => Read(text));

        Assert.Contains("nested more than 200 deep", exception.Message);
    }

    private RdfTerm ReadValue(string written) =>
        Read($"@prefix ex: <http://example.com/> . <s:s> <p:p> {written} .").Single().Object;
}
