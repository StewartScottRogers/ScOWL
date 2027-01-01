using ScOWL.Command.Abstractions;
using ScOWL.Databases.Abstractions;
using ScOWL.Formats.Turtle;
using ScOWL.Rdf;

namespace ScOWL.Commands;

[TestClass]
public sealed class CommandCancellationTests
{
    [TestMethod]
    [DataRow("ask", "--ontology|.|--query|SELECT ?s { ?s <x:/p> ?o }")]
    [DataRow("check", "--ontology|.")]
    [DataRow("coverage", "--ontology|.")]
    [DataRow("draft", "")]
    [DataRow("explain", "--ontology|.|--query|SELECT ?s { ?s <x:/p> ?o }")]
    [DataRow("test", "--ontology|.|--questions|.")]
    public void Run_CommandThatOpensADatabase_HandsItTheCancellation(string name, string arguments)
    {
        RecordingDatabase database = new();
        OneFile files = new();
        TurtleReader[] readers = [new TurtleReader()];
        IDatabaseProvider[] providers = [database];
        IScOWLCommand command = new IScOWLCommand[]
        {
            new AskCommand(readers, files, providers, _ => null),
            new CheckCommand(readers, files, providers, _ => null),
            new CoverageCommand(readers, files, providers, _ => null),
            new DraftCommand(providers, _ => null),
            new ExplainCommand(readers, files, providers, _ => null),
            new TestCommand(readers, files, providers, _ => null),
        }.Single(candidate => candidate.Name == name);
        using CancellationTokenSource cancellation = new();
        using StringWriter output = new();
        string[] all = [.. arguments.Split('|', StringSplitOptions.RemoveEmptyEntries), "--database", "recording", "--connection", "x"];

        _ = command.Run(new ScOWLInvocation(all, TextReader.Null, output, output, cancellation.Token));

        Assert.AreEqual(cancellation.Token, database.Token, output.ToString());
    }

    // Every file is this one, which links one column and also does as a question.
    private sealed class OneFile : IFileSource
    {
        public IReadOnlyList<string> List(string path, IReadOnlyList<string> extensions) => ["a" + extensions[0]];

        public TextReader Open(string path) => new StringReader(path.EndsWith(".rq", StringComparison.Ordinal)
            ? "SELECT ?s { ?s ?p ?o }"
            : """
              @prefix rr: <http://www.w3.org/ns/r2rml#> .
              <x:/S> rr:logicalTable [ rr:tableName "Store" ] ; rr:subjectMap [ rr:template "x:/{ID}" ] ;
                  rr:predicateObjectMap [ rr:predicate <x:/p> ; rr:objectMap [ rr:column "Name" ] ] .
              """);

        public string BaseIriOf(string path) => "http://base.example/" + path;
    }

    private sealed class RecordingDatabase : IDatabaseProvider
    {
        public string Name => "recording";

        public string Description => "For tests";

        public DatabaseCapabilities Capabilities => DatabaseCapabilities.Read;

        public CancellationToken Token { get; private set; }

        public IDatabaseSession Open(string connectionInformation) => throw new DatabaseException("Opened without the cancellation.");

        public IDatabaseSession Open(string connectionInformation, CancellationToken cancellationToken)
        {
            Token = cancellationToken;
            throw new DatabaseException("This far is enough.");
        }
    }
}
