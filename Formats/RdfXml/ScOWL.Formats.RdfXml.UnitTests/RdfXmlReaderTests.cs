using ScOWL.Rdf;

namespace ScOWL.Formats.RdfXml;

[TestClass]
public sealed class RdfXmlReaderTests : ReaderContractTests
{
    private const string Example = "http://example.com/";
    private const string RootStart = """<rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#" xmlns:ex="http://example.com/">""";

    private static readonly Iri Thing = new("http://base.example/file#t");

    protected override IRdfReader Reader { get; } = new RdfXmlReader();

    protected override string StoreFile => """
        <?xml version="1.0"?>
        <!DOCTYPE rdf:RDF [ <!ENTITY owl "http://www.w3.org/2002/07/owl#"> <!ENTITY xsd "http://www.w3.org/2001/XMLSchema#"> ]>
        <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#" xmlns:rdfs="http://www.w3.org/2000/01/rdf-schema#"
                 xmlns:owl="&owl;" xmlns:ex="http://example.com/">
          <!-- a comment -->
          <owl:Class rdf:about="http://example.com/Store">
            <rdfs:label xml:lang="EN">K&#228;se &amp; Co</rdfs:label>
            <ex:size rdf:datatype="&xsd;integer">5</ex:size>
            <ex:near rdf:resource="#here"/>
            <ex:owner><rdf:Description ex:name="Ann"/></ex:owner>
          </owl:Class>
        </rdf:RDF>
        """;

    protected override string FileBrokenOnLine2 => RootStart + "\n<ex:Store></rdf:RDF>";

    [TestMethod]
    public void Read_RootThatIsAThing_NeedsNoRdfElement()
    {
        Triple triple = Read("""<ex:Store xmlns:ex="http://example.com/"/>""").Single();

        Assert.AreEqual(new Iri(Example + "Store"), triple.Object);
        Assert.IsInstanceOfType<BlankNode>(triple.Subject);
    }

    [TestMethod]
    [DataRow("<ex:p>a <!-- no -->b</ex:p>", "a b")]
    [DataRow("<ex:p/>", "")]
    [DataRow("<ex:p>  </ex:p>", "  ")]
    [DataRow("<ex:p><![CDATA[<b>]]></ex:p>", "<b>")]
    public void Read_Text_IsKeptAsItIs(string property, string expected)
    {
        Assert.AreEqual(new Literal(expected), ReadProperty(property).Single().Object);
    }

    [TestMethod]
    public void Read_LanguageAndBase_ReachInnerElementsUntilChanged()
    {
        Triple[] triples = Read(RootStart.Replace(">", " xml:lang='de' xml:base='http://other.example/x/y'>")
            + "<rdf:Description rdf:about='z'><ex:p>a</ex:p><ex:p xml:lang=''>b</ex:p><ex:p rdf:datatype='#d'>c</ex:p></rdf:Description></rdf:RDF>");

        Assert.IsTrue(triples.All(triple => triple.Subject == new Iri("http://other.example/x/z")));
        CollectionAssert.AreEqual(
            new[] { new Literal("a", Vocabulary.RdfLangString, "de"), new Literal("b"), new Literal("c", "http://other.example/x/y#d") },
            triples.Select(triple => triple.Object).ToArray());
    }

    [TestMethod]
    public void Read_NodeId_IsTheSameNodeThroughoutTheFile()
    {
        Triple[] triples = ReadThings("<rdf:Description rdf:nodeID='n' ex:p='1'/><rdf:Description rdf:ID='t'><ex:q rdf:nodeID='n'/></rdf:Description>");

        Assert.AreEqual(triples[0].Subject, triples[1].Object);
        Assert.AreEqual(Thing, triples[1].Subject);
    }

    [TestMethod]
    public void Read_PropertyWithAttributes_DescribesItsValue()
    {
        Triple[] triples = ReadProperty("<ex:p rdf:resource='#v' ex:q='1' rdf:type='#C'/>");

        Iri value = new("http://base.example/file#v");
        CollectionAssert.AreEquivalent(
            new[]
            {
                new Triple(value, new Iri(Example + "q"), new Literal("1"), 1),
                new Triple(value, new Iri(Vocabulary.RdfType), new Iri("http://base.example/file#C"), 1),
                new Triple(Thing, new Iri(Example + "p"), value, 1),
            },
            triples);
    }

    [TestMethod]
    public void Read_ParseTypeResource_IsAThingWithoutAName()
    {
        Triple[] triples = ReadProperty("<ex:p rdf:parseType='Resource'><ex:q>1</ex:q></ex:p>");

        Assert.HasCount(2, triples);
        Assert.AreEqual(triples[0].Subject, triples[1].Object);
    }

    [TestMethod]
    public void Read_ParseTypeCollection_BecomesFirstAndRest()
    {
        Triple[] triples = ReadProperty("<ex:p rdf:parseType='Collection'><rdf:Description rdf:about='#a'/><rdf:Description rdf:about='#b'/></ex:p>");

        RdfTerm start = triples.Single(triple => triple.Predicate.Value == Example + "p").Object;
        RdfTerm second = ValueOf(triples, start, Vocabulary.RdfRest);
        Assert.AreEqual(new Iri("http://base.example/file#a"), ValueOf(triples, start, Vocabulary.RdfFirst));
        Assert.AreEqual(new Iri("http://base.example/file#b"), ValueOf(triples, second, Vocabulary.RdfFirst));
        Assert.AreEqual(new Iri(Vocabulary.RdfNil), ValueOf(triples, second, Vocabulary.RdfRest));
    }

    [TestMethod]
    public void Read_EmptyCollection_IsNil()
    {
        Assert.AreEqual(new Iri(Vocabulary.RdfNil), ReadProperty("<ex:p rdf:parseType='Collection'/>").Single().Object);
    }

    [TestMethod]
    public void Read_ParseTypeLiteral_KeepsTheXml()
    {
        Literal literal = (Literal)ReadProperty("<ex:p rdf:parseType='Literal'>a <b>c</b></ex:p>").Single().Object;

        Assert.AreEqual(new Literal("a <b>c</b>", Vocabulary.RdfXmlLiteral), literal);
    }

    [TestMethod]
    public void Read_ListItems_AreNumbered()
    {
        CollectionAssert.AreEqual(
            new[] { "_1", "_2" },
            ReadProperty("<rdf:li>a</rdf:li><rdf:li>b</rdf:li>").Select(triple => triple.Predicate.Value.Split('#')[1]).ToArray());
    }

    [TestMethod]
    public void Read_PropertyWithAnId_CanBeSpokenAbout()
    {
        Triple[] triples = ReadProperty("<ex:p rdf:ID='s'>v</ex:p>");

        Iri statement = new("http://base.example/file#s");
        Assert.HasCount(5, triples);
        Assert.AreEqual(Thing, ValueOf(triples, statement, Vocabulary.RdfSubject));
        Assert.AreEqual(new Iri(Example + "p"), ValueOf(triples, statement, Vocabulary.RdfPredicate));
        Assert.AreEqual(new Literal("v"), ValueOf(triples, statement, Vocabulary.RdfObject));
    }

    [TestMethod]
    [DataRow("<ex:p>text<ex:C/></ex:p>", "text cannot stand here")]
    [DataRow("<ex:p><ex:C/><ex:D/></ex:p>", "only one thing")]
    [DataRow("<ex:p rdf:resource='#a'>text</ex:p>", "text cannot stand here")]
    [DataRow("<ex:p rdf:resource='#a' rdf:nodeID='b'/>", "only one of rdf:resource and rdf:nodeID")]
    [DataRow("<ex:p rdf:resource='a b'/>", "'a b' is not an IRI")]
    [DataRow("<ex:p rdf:nodeID='1 2'/>", "needs a plain name")]
    [DataRow("<ex:p rdf:nodeID=''/>", "needs a plain name")]
    [DataRow("<ex:p IRI='#a'/>", "'IRI' needs a namespace")]
    [DataRow("<ex:p rdf:bagID='a'/>", "'bagID' cannot stand here")]
    [DataRow("<ex:p rdf:parseType='Resource' ex:q='1'/>", "'q' cannot stand here")]
    [DataRow("<ex:p rdf:ID='t'>v</ex:p>", "'t' is used twice")]
    [DataRow("<p/>", "<p> needs a namespace")]
    [DataRow("<rdf:Description/>", "cannot stand for a property")]
    [DataRow("<ex:p><rdf:li/></ex:p>", "cannot stand for a thing")]
    [DataRow("<ex:p><ex:C rdf:about='#a' rdf:ID='b'/></ex:p>", "only one of rdf:about")]
    [DataRow("<ex:p>&unknown;</ex:p>", "undeclared entity")]
    public void Read_Mistake_SaysWhatIsWrong(string property, string expected)
    {
        RdfFormatException exception = Assert.ThrowsExactly<RdfFormatException>(() => ReadProperty(property));

        Assert.Contains(expected, exception.Message);
        Assert.StartsWith("broken.file(1,", exception.Message);
    }

    [TestMethod]
    public void Read_EmptyFile_IsRefused()
    {
        Assert.Contains("Root element is missing", Assert.ThrowsExactly<RdfFormatException>(() => Read("")).Message);
    }

    [TestMethod]
    public void Read_HostileNesting_IsRefusedInsteadOfEndingTheProcess()
    {
        string nested = string.Concat(Enumerable.Repeat("<ex:p><ex:C>", 500_000)) + string.Concat(Enumerable.Repeat("</ex:C></ex:p>", 500_000));
        string nestedResources = string.Concat(Enumerable.Repeat("<ex:p rdf:parseType='Resource'>", 500_000)) + string.Concat(Enumerable.Repeat("</ex:p>", 500_000));

        Assert.Contains("nested more than 400 deep", Assert.ThrowsExactly<RdfFormatException>(() => ReadProperty(nested)).Message);
        Assert.Contains("nested more than 400 deep", Assert.ThrowsExactly<RdfFormatException>(() => ReadProperty(nestedResources)).Message);
    }

    [TestMethod]
    public void Read_HostileEntities_AreStopped()
    {
        string entities = "<!ENTITY e0 'xxxxxxxxxx'>" + string.Concat(Enumerable.Range(1, 9)
            .Select(level => $"<!ENTITY e{level} '{string.Concat(Enumerable.Repeat($"&e{level - 1};", 10))}'>"));

        Assert.ThrowsExactly<RdfFormatException>(() => Read($"<!DOCTYPE x [ {entities} ]><x>&e9;</x>"));
    }

    [TestMethod]
    public void Read_EntityFromAnotherFile_IsNeverOpened()
    {
        string secretFile = Path.GetTempFileName();
        try
        {
            File.WriteAllText(secretFile, "secret");
            string text = $"<!DOCTYPE x [ <!ENTITY e SYSTEM '{new Uri(secretFile).AbsoluteUri}'> ]><ex:C xmlns:ex='http://example.com/'><ex:p>&e;</ex:p></ex:C>";

            Triple[] triples = [];
            try
            {
                triples = Read(text);
            }
            catch (RdfFormatException)
            {
                // Refusing the file is as good as reading nothing from the other one.
            }

            Assert.IsFalse(triples.Any(triple => triple.Object is Literal { Text: "secret" }));
        }
        finally
        {
            File.Delete(secretFile);
        }
    }

    private static RdfTerm ValueOf(Triple[] triples, RdfTerm subject, string predicate) =>
        triples.Single(triple => triple.Subject == subject && triple.Predicate.Value == predicate).Object;

    private Triple[] ReadProperty(string property) => ReadThings($"<rdf:Description rdf:ID='t'>{property}</rdf:Description>");

    private Triple[] ReadThings(string things) => Read(RootStart + things + "</rdf:RDF>");
}
