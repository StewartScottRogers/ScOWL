using ScOWL.Command.Abstractions;
using ScOWL.Commands;
using ScOWL.Formats.Turtle;

namespace ScOWL.Databases.Sqlite;

/// <summary>Asks a real file questions that SQLite refuses.</summary>
[TestClass]
public sealed class RefusedQuestionTests : IDisposable
{
    private const string Ontology = """
        @prefix rr: <http://www.w3.org/ns/r2rml#> .
        @prefix ex: <http://example.com/> .
        ex:Thing rr:logicalTable [ rr:tableName "Thing" ] ; rr:subjectMap [ rr:template "x:/{Id}" ; rr:class ex:Thing ] ;
            rr:predicateObjectMap [ rr:predicate ex:size ; rr:objectMap [ rr:column "Size" ] ] .
        ex:Gone rr:logicalTable [ rr:tableName "Gone" ] ; rr:subjectMap [ rr:template "y:/{Id}" ; rr:class ex:Gone ] .
        """;

    private const int Many = 1_000;

    private readonly TestFile _file = new("CREATE TABLE Thing (Id INTEGER PRIMARY KEY, Size INTEGER)", "INSERT INTO Thing VALUES (1, 1)");
    private readonly string _ontology = Path.Combine(Path.GetTempPath(), $"scowl-{Guid.NewGuid():N}.ttl");
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    public RefusedQuestionTests() => File.WriteAllText(_ontology, Ontology);

    public void Dispose()
    {
        _file.Dispose();
        File.Delete(_ontology);
        _output.Dispose();
        _error.Dispose();
    }

    [TestMethod]
    public void Ask_ManyConditionsInOneFilter_AnswersOrSaysThatItIsTooLarge() =>
        AssertAnsweredOrTooLarge($"SELECT ?s {{ ?s ex:size ?y FILTER({string.Join(" || ", Numbers().Select(number => $"?y = {number}"))}) }}");

    [TestMethod]
    public void Ask_ManyValuesInIn_AnswersOrSaysThatItIsTooLarge() =>
        AssertAnsweredOrTooLarge($"SELECT ?s {{ ?s ex:size ?y FILTER(?y IN ({string.Join(", ", Numbers())})) }}");

    [TestMethod]
    public void Ask_ManyStatements_AnswersOrSaysThatItIsTooLarge() =>
        AssertAnsweredOrTooLarge($"SELECT ?s1 {{ {string.Join(" ", Numbers().Select(number => $"?s{number} ex:size ?y ."))} }}");

    [TestMethod]
    [DataRow("csv")]
    [DataRow("json")]
    public void Ask_TableThatIsNotThere_PrintsNothing(string format)
    {
        Assert.AreEqual(ScOWLExitCodes.Failure, Ask("SELECT ?s { ?s a ex:Gone }", "--format", format));

        Assert.AreEqual(string.Empty, _output.ToString());
        Assert.Contains("no such table", _error.ToString());
    }

    [TestMethod]
    public void Explain_QuestionTooLargeForSqlite_IsRefused()
    {
        string question = $"SELECT ?s {{ ?s ex:size ?y FILTER(?y IN ({string.Join(", ", Numbers())})) }}";

        int exitCode = Run(new ExplainCommand([new TurtleReader()], new DiskFileSource(), [new SqliteProvider()], _ => null), question);

        Assert.AreEqual(ScOWLExitCodes.Failure, exitCode);
        Assert.AreEqual(string.Empty, _output.ToString());
        Assert.Contains("too large for SQLite", _error.ToString());
    }

    private static IEnumerable<int> Numbers() => Enumerable.Range(1, Many);

    private void AssertAnsweredOrTooLarge(string question)
    {
        int exitCode = Ask(question);

        if (exitCode == ScOWLExitCodes.Success)
        {
            Assert.Contains("x:/1", _output.ToString());
            return;
        }

        Assert.AreEqual(ScOWLExitCodes.Failure, exitCode);
        Assert.AreEqual(string.Empty, _output.ToString());
        Assert.AreEqual($"scowl ask: The question is too large for SQLite. Ask a smaller one, with fewer conditions, values or statements.{Environment.NewLine}", _error.ToString());
    }

    private int Ask(string question, params string[] more) =>
        Run(new AskCommand([new TurtleReader()], new DiskFileSource(), [new SqliteProvider()], _ => null), question, more);

    private int Run(IScOWLCommand command, string question, params string[] more) =>
        command.Run(new ScOWLInvocation(
            ["--ontology", _ontology, "--database", "sqlite", "--connection", _file.Path, "--query", "PREFIX ex: <http://example.com/> " + question, .. more],
            TextReader.Null,
            _output,
            _error,
            CancellationToken.None));
}
