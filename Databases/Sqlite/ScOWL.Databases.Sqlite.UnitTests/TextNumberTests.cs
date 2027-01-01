using ScOWL.Command.Abstractions;
using ScOWL.Commands;
using ScOWL.Databases.Abstractions;
using ScOWL.Formats.Turtle;

namespace ScOWL.Databases.Sqlite;

/// <summary>Columns of texts that the ontology files call numbers.</summary>
[TestClass]
public sealed class TextNumberTests : IDisposable
{
    private readonly string _ontology = Path.Combine(Path.GetTempPath(), $"scowl-{Guid.NewGuid():N}.ttl");

    private readonly TestFile _file = new(
        "CREATE TABLE Item (Id INTEGER PRIMARY KEY, Old TEXT, New VARCHAR(10), Seen CHARACTER(3), Count INTEGER)",
        "INSERT INTO Item VALUES (1, '60', '100', '9', 9), (2, '100', '8', '10', 10)");

    public TextNumberTests() => File.WriteAllText(_ontology, """
        @prefix rr: <http://www.w3.org/ns/r2rml#> . @prefix xsd: <http://www.w3.org/2001/XMLSchema#> . @prefix e: <http://example.com/> .
        e:Items rr:logicalTable [ rr:tableName "Item" ] ; rr:subjectMap [ rr:template "http://example.com/item/{Id}" ; rr:class e:Item ] ;
            rr:predicateObjectMap [ rr:predicate e:old ; rr:objectMap [ rr:column "Old" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate e:new ; rr:objectMap [ rr:column "new" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate e:count ; rr:objectMap [ rr:column "Count" ; rr:datatype xsd:integer ] ] .
        """);

    public void Dispose()
    {
        File.Delete(_ontology);
        _file.Dispose();
    }

    [TestMethod]
    [DataRow("ask")]
    [DataRow("explain")]
    public void Command_ARiseThatTextsWouldCallAFall_IsRefused(string command)
    {
        const string Question = "PREFIX e: <http://example.com/> SELECT ?i (?old - ?new AS ?fall) { ?i e:old ?old ; e:new ?new FILTER(?new < ?old) }";
        string[] arguments = ["--ontology", _ontology, "--database", "sqlite", "--connection", _file.Path, "--query", Question];
        OntologyCommand run = command == "ask"
            ? new AskCommand([new TurtleReader()], new DiskFileSource(), [new SqliteProvider()], _ => null)
            : new ExplainCommand([new TurtleReader()], new DiskFileSource(), [new SqliteProvider()], _ => null);
        using StringWriter output = new();

        using StringWriter error = new();

        int exitCode = run.Run(new ScOWLInvocation(arguments, TextReader.Null, output, error, CancellationToken.None));

        Assert.AreEqual(ScOWLExitCodes.Failure, exitCode);
        Assert.Contains("of the table Item holds texts", error.ToString());
        Assert.AreEqual(string.Empty, output.ToString());
    }

    [TestMethod]
    public void Check_ColumnsOfTextsCalledNumbers_AreReportedAndFail()
    {
        using StringWriter output = new();
        string[] arguments = ["--ontology", _ontology, "--database", "sqlite", "--connection", _file.Path];

        int exitCode = new CheckCommand([new TurtleReader()], new DiskFileSource(), [new SqliteProvider()], _ => null)
            .Run(new ScOWLInvocation(arguments, TextReader.Null, output, TextWriter.Null, CancellationToken.None));

        Assert.AreEqual(ScOWLExitCodes.Failure, exitCode);
        Assert.Contains("Texts, not numbers: Item, column Old.", output.ToString());
        Assert.Contains("Texts, not numbers: Item, column new.", output.ToString());
        Assert.DoesNotContain("column Count", output.ToString());
    }

    [TestMethod]
    public void HoldsTexts_FollowsSqlitesRuleForTheDeclaredType()
    {
        using IDatabaseSession session = new SqliteProvider().Open(_file.Path);
        TableName item = new("main", "item");

        Assert.IsTrue(session.HoldsTexts(item, "old"));
        Assert.IsTrue(session.HoldsTexts(item, "New"));
        Assert.IsTrue(session.HoldsTexts(item, "Seen"));
        Assert.IsFalse(session.HoldsTexts(item, "Count"));
    }
}
