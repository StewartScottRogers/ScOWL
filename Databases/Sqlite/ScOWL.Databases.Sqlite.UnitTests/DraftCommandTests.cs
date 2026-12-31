using ScOWL.Command.Abstractions;
using ScOWL.Commands;
using ScOWL.Formats.Turtle;

namespace ScOWL.Databases.Sqlite;

/// <summary>Drafts an ontology from a real file, and uses it.</summary>
[TestClass]
public sealed class DraftCommandTests : IDisposable
{
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();
    private readonly string _ontology = Path.Combine(Path.GetTempPath(), $"scowl-{Guid.NewGuid():N}.ttl");

    public void Dispose()
    {
        File.Delete(_ontology);
        _output.Dispose();
        _error.Dispose();
    }

    [TestMethod]
    public void Draft_OddNames_GivesAnOntologyThatCheckAndAskCanUse()
    {
        using TestFile file = new(
            """"CREATE TABLE "Käse Place" ("b ""c""" INTEGER, a INTEGER, "x{y}\z" TEXT, PRIMARY KEY ("b ""c""", a))"""",
            """CREATE TABLE "My.Visit" (Id INTEGER PRIMARY KEY AUTOINCREMENT, B INTEGER, A INTEGER, FOREIGN KEY (B, A) REFERENCES "Käse Place")""",
            "CREATE TABLE Loose (X INTEGER)",
            "INSERT INTO \"Käse Place\" VALUES (2, 1, 'Oslo'), (1, 2, 'Rome')",
            "INSERT INTO \"My.Visit\" VALUES (7, 2, 1)");

        Assert.AreEqual(ScOWLExitCodes.Success, Run(new DraftCommand([new SqliteProvider()], _ => null), "--database", "sqlite", "--connection", file.Path));

        string draft = Take();
        Assert.Contains("A person has to check it.", draft.Split("@prefix")[0]);
        Assert.AreEqual($"scowl draft: warning: Loose has no primary key, so nothing says which row is which. It is left out.{Environment.NewLine}", _error.ToString());
        File.WriteAllText(_ontology, draft);
        string[] options = ["--ontology", _ontology, "--database", "sqlite", "--connection", file.Path];

        Assert.AreEqual(ScOWLExitCodes.Success, Run(new CheckCommand([new TurtleReader()], new DiskFileSource(), [new SqliteProvider()], _ => null), options));
        Assert.Contains("6 of 6 linked columns", Take());

        const string Question = "PREFIX db: <http://example.com/> SELECT ?visit ?place ?name { ?visit db:My_Visit.ref-B_A ?place . ?place db:Käse_Place.x_y__z ?name }";
        Assert.AreEqual(ScOWLExitCodes.Success, Run(new AskCommand([new TurtleReader()], new DiskFileSource(), [new SqliteProvider()], _ => null), [.. options, "--query", Question]));
        CollectionAssert.AreEqual(
            new[] { "visit,place,name", "http://example.com/My_Visit/7,http://example.com/Käse_Place/2/1,Oslo" },
            Take().Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries));
    }

    [TestMethod]
    public void Draft_NoTableWithAPrimaryKey_FailsAndWritesNothing()
    {
        using TestFile file = new("CREATE TABLE Loose (X INTEGER)");

        Assert.AreEqual(ScOWLExitCodes.Failure, Run(new DraftCommand([new SqliteProvider()], _ => null), "--database", "sqlite", "--connection", file.Path));

        Assert.AreEqual(string.Empty, Take());
        Assert.Contains("there is no table to describe", _error.ToString());
    }

    [TestMethod]
    [DataRow("needs an IRI that ends in / or #", "--base", "shop")]
    [DataRow("unexpected argument 'more'", "more")]
    public void Draft_WrongCommandLine_IsAUsageError(string expected, params string[] arguments)
    {
        Assert.AreEqual(ScOWLExitCodes.UsageError, Run(new DraftCommand([new SqliteProvider()], _ => null), ["--database", "sqlite", "--connection", "none.db", .. arguments]));

        Assert.Contains(expected, _error.ToString());
    }

    private int Run(IScOWLCommand command, params string[] arguments) =>
        command.Run(new ScOWLInvocation(arguments, TextReader.Null, _output, _error, CancellationToken.None));

    private string Take()
    {
        string text = _output.ToString();
        _output.GetStringBuilder().Clear();
        return text;
    }
}
