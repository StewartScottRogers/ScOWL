using ScOWL.Command.Abstractions;
using ScOWL.Commands;
using ScOWL.Formats.Turtle;

namespace ScOWL.Databases.Sqlite;

/// <summary>A word in a column of numbers, which SQLite keeps. No calculation or comparison counts it as a number.</summary>
[TestClass]
public sealed class WordInNumberColumnTests : IDisposable
{
    private readonly string _ontology = Path.Combine(Path.GetTempPath(), $"scowl-{Guid.NewGuid():N}.ttl");

    private readonly TestFile _file = new(
        "CREATE TABLE Item (Id INTEGER PRIMARY KEY, Exact DECIMAL(9,2))",
        "INSERT INTO Item VALUES (1, 'abc'), (2, 2.5), (3, -4)");

    public WordInNumberColumnTests() => File.WriteAllText(_ontology, """
        @prefix rr: <http://www.w3.org/ns/r2rml#> . @prefix xsd: <http://www.w3.org/2001/XMLSchema#> . @prefix e: <http://example.com/> .
        e:Items rr:logicalTable [ rr:tableName "Item" ] ; rr:subjectMap [ rr:template "http://example.com/item/{Id}" ; rr:class e:Item ] ;
            rr:predicateObjectMap [ rr:predicate e:id ; rr:objectMap [ rr:column "Id" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate e:exact ; rr:objectMap [ rr:column "Exact" ; rr:datatype xsd:decimal ] ] .
        """);

    public void Dispose()
    {
        File.Delete(_ontology);
        _file.Dispose();
    }

    [TestMethod]
    [DataRow("ABS(?v)", "1, 2,2.5 3,4")]
    [DataRow("ROUND(?v)", "1, 2,3 3,-4")]
    [DataRow("?v + 1", "1, 2,3.5 3,-3")]
    public void Ask_CalculationWithAWord_GivesNoValue(string value, string expected) =>
        AssertAnswer($"SELECT ?i ?r {{ ?t e:id ?i ; e:exact ?v BIND({value} AS ?r) }} ORDER BY ?i", $"i,r {expected}");

    [TestMethod]
    [DataRow("?v > 0", "2")]
    [DataRow("?v >= 0", "2")]
    [DataRow("?v < 0", "3")]
    [DataRow("?v <= 0", "3")]
    [DataRow("0 < ?v", "2")]
    [DataRow("?v != 2.5", "3")]
    [DataRow("!(?v = 2.5)", "3")]
    [DataRow("!(?v > 0)", "3")]
    [DataRow("?v = 0", "")]
    [DataRow("?v NOT IN (2.5)", "3")]
    public void Ask_FilterOnAWord_LeavesItOut(string condition, string expected) =>
        AssertAnswer($"SELECT ?i {{ ?t e:id ?i ; e:exact ?v FILTER({condition}) }} ORDER BY ?i", $"i {expected}".TrimEnd());

    [TestMethod]
    public void Ask_TotalAndAverageOfAColumnWithAWord_DoNotCountIt() =>
        AssertAnswer("SELECT (SUM(?v) AS ?s) (AVG(?v) AS ?a) { ?t e:exact ?v }", "s,a -1.5,-0.75");

    private void AssertAnswer(string question, string expected)
    {
        using StringWriter output = new();
        using StringWriter error = new();
        string[] arguments = ["--ontology", _ontology, "--database", "sqlite", "--connection", _file.Path, "--query",
            "PREFIX e: <http://example.com/> " + question];

        int exitCode = new AskCommand([new TurtleReader()], new DiskFileSource(), [new SqliteProvider()], _ => null)
            .Run(new ScOWLInvocation(arguments, TextReader.Null, output, error, CancellationToken.None));

        Assert.AreEqual(ScOWLExitCodes.Success, exitCode, error.ToString());
        Assert.AreEqual(expected, string.Join(' ', output.ToString().Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries)));
    }
}
