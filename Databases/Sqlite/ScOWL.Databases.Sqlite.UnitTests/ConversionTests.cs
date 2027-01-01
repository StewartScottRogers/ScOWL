using ScOWL.Command.Abstractions;
using ScOWL.Commands;
using ScOWL.Formats.Turtle;

namespace ScOWL.Databases.Sqlite;

/// <summary>CEIL, FLOOR and the conversions on values that only SQLite keeps, such as a word in a column of numbers.</summary>
[TestClass]
public sealed class ConversionTests : IDisposable
{
    private readonly string _ontology = Path.Combine(Path.GetTempPath(), $"scowl-{Guid.NewGuid():N}.ttl");

    private readonly TestFile _file = new(
        "CREATE TABLE Item (Id INTEGER PRIMARY KEY, Whole INTEGER, Exact DECIMAL(9,2), Real REAL, Written TEXT)",
        "INSERT INTO Item VALUES (1, 'abc', 'abc', 'abc', 'abc')",
        "INSERT INTO Item VALUES (2, 1.5, NULL, 9e999, '123456789012345678')",
        "INSERT INTO Item VALUES (3, -2.5, NULL, 1e30, '1234567890123456789')",
        "INSERT INTO Item VALUES (4, 9223372036854775807, -2.5, -2.5, char(9) || ' +5' || char(13, 10))",
        "INSERT INTO Item VALUES (5, NULL, NULL, NULL, '0.1234567890')",
        "INSERT INTO Item VALUES (6, NULL, NULL, NULL, '0.12345678901')",
        "INSERT INTO Item VALUES (7, NULL, NULL, NULL, '1234567.890123456')",
        "INSERT INTO Item VALUES (8, NULL, NULL, NULL, '7b')");

    public ConversionTests() => File.WriteAllText(_ontology, """
        @prefix rr: <http://www.w3.org/ns/r2rml#> . @prefix xsd: <http://www.w3.org/2001/XMLSchema#> . @prefix e: <http://example.com/> .
        e:Items rr:logicalTable [ rr:tableName "Item" ] ; rr:subjectMap [ rr:template "http://example.com/item/{Id}" ; rr:class e:Item ] ;
            rr:predicateObjectMap [ rr:predicate e:id ; rr:objectMap [ rr:column "Id" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate e:whole ; rr:objectMap [ rr:column "Whole" ; rr:datatype xsd:integer ] ] ,
                [ rr:predicate e:exact ; rr:objectMap [ rr:column "Exact" ; rr:datatype xsd:decimal ] ] ,
                [ rr:predicate e:real ; rr:objectMap [ rr:column "Real" ; rr:datatype xsd:double ] ] ,
                [ rr:predicate e:written ; rr:objectMap [ rr:column "Written" ; rr:datatype xsd:string ] ] .
        """);

    public void Dispose()
    {
        File.Delete(_ontology);
        _file.Dispose();
    }

    // Each row of the expected text is the Id and the result. A row without a result is not there.
    [TestMethod]
    [DataRow("FLOOR(?v)", "whole", "2,1 3,-3 4,9223372036854775807")]
    [DataRow("CEIL(?v)", "whole", "2,2 3,-2 4,9223372036854775807")]
    [DataRow("xsd:integer(?v)", "whole", "2,1 3,-2 4,9223372036854775807")]
    [DataRow("xsd:decimal(?v)", "whole", "2,1.5 3,-2.5 4,9223372036854775807")]
    [DataRow("FLOOR(?v)", "exact", "4,-3")]
    [DataRow("CEIL(?v)", "exact", "4,-2")]
    [DataRow("xsd:integer(?v)", "exact", "4,-2")]
    [DataRow("xsd:decimal(?v)", "exact", "4,-2.5")]
    [DataRow("xsd:double(?v)", "exact", "4,-2.5")]
    [DataRow("FLOOR(?v)", "real", "2,INF 3,1E+30 4,-3")]
    [DataRow("CEIL(?v)", "real", "2,INF 3,1E+30 4,-2")]
    [DataRow("xsd:double(?v)", "real", "2,INF 3,1E+30 4,-2.5")]
    [DataRow("xsd:integer(?v)", "real", "4,-2")]
    [DataRow("xsd:integer(?v)", "written", "2,123456789012345678 4,5")]
    [DataRow("xsd:decimal(?v)", "written", "4,5 5,0.123456789")]
    public void Ask_ValueThatCannotBeConverted_GivesNoValue(string value, string property, string expected)
    {
        (int exitCode, string[] answer, string error) = Ask(
            $"SELECT ?i ?r {{ ?t e:id ?i ; e:{property} ?v BIND({value} AS ?r) FILTER(BOUND(?r)) }} ORDER BY ?i");

        Assert.AreEqual(ScOWLExitCodes.Success, exitCode, error);
        Assert.AreEqual($"i,r {expected}", string.Join(' ', answer));
    }

    private (int ExitCode, string[] Answer, string Error) Ask(string question)
    {
        using StringWriter output = new();
        using StringWriter error = new();
        string[] arguments = ["--ontology", _ontology, "--database", "sqlite", "--connection", _file.Path, "--query",
            "PREFIX e: <http://example.com/> PREFIX xsd: <http://www.w3.org/2001/XMLSchema#> " + question];

        int exitCode = new AskCommand([new TurtleReader()], new DiskFileSource(), [new SqliteProvider()], _ => null)
            .Run(new ScOWLInvocation(arguments, TextReader.Null, output, error, CancellationToken.None));

        return (exitCode, output.ToString().Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries), error.ToString());
    }
}
