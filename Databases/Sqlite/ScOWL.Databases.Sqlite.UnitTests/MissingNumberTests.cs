using ScOWL.Command.Abstractions;
using ScOWL.Commands;
using ScOWL.Formats.Turtle;

namespace ScOWL.Databases.Sqlite;

/// <summary>Counts a missing number as zero, in the way that the README recommends.</summary>
[TestClass]
public sealed class MissingNumberTests : IDisposable
{
    private readonly string _ontology = Path.Combine(Path.GetTempPath(), $"scowl-{Guid.NewGuid():N}.ttl");

    public void Dispose() => File.Delete(_ontology);

    [TestMethod]
    [DataRow("decimal", "1.5", "2.25", "13.75,2.75")]
    [DataRow("double", "1.5", "2.25", "13.75,2.75")]
    [DataRow("float", "1.5", "2.25", "13.75,2.75")]
    [DataRow("int", "1", "2", "13,2.6")]
    [DataRow("long", "1", "2", "13,2.6")]
    [DataRow("integer", "1", "2", "13,2.6")]
    public void Ask_TotalOfPricesWithSomeMissing_CountsThemAsZero(string datatype, string first, string second, string total)
    {
        using TestFile file = new(
            "CREATE TABLE Item (Id INTEGER PRIMARY KEY, Name TEXT, Price REAL)",
            $"INSERT INTO Item VALUES (1, 'a', {first}), (2, 'b', NULL), (3, 'c', {second}), (4, 'd', 10), (5, 'e', NULL)");
        File.WriteAllText(_ontology, $$"""
            @prefix rr: <http://www.w3.org/ns/r2rml#> . @prefix xsd: <http://www.w3.org/2001/XMLSchema#> . @prefix e: <http://example.com/> .
            e:Items rr:logicalTable [ rr:tableName "Item" ] ; rr:subjectMap [ rr:template "http://example.com/item/{Id}" ; rr:class e:Item ] ;
                rr:predicateObjectMap [ rr:predicate e:name ; rr:objectMap [ rr:column "Name" ] ] ,
                    [ rr:predicate e:price ; rr:objectMap [ rr:column "Price" ; rr:datatype xsd:{{datatype}} ] ] .
            """);

        string[] answer = Ask(file, "SELECT (SUM(COALESCE(?p, 0)) AS ?s) (AVG(COALESCE(?p, 0)) AS ?a) { ?i e:name ?n OPTIONAL { ?i e:price ?p } }");

        CollectionAssert.AreEqual(new[] { "s,a", total }, answer);
    }

    private string[] Ask(TestFile file, string question)
    {
        using StringWriter output = new();
        using StringWriter error = new();
        string[] arguments = ["--ontology", _ontology, "--database", "sqlite", "--connection", file.Path, "--query", "PREFIX e: <http://example.com/> " + question];

        int exitCode = new AskCommand([new TurtleReader()], new DiskFileSource(), [new SqliteProvider()], _ => null)
            .Run(new ScOWLInvocation(arguments, TextReader.Null, output, error, CancellationToken.None));

        Assert.AreEqual(ScOWLExitCodes.Success, exitCode, error.ToString());
        return output.ToString().Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
    }
}
