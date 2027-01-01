using ScOWL.Command.Abstractions;
using ScOWL.Ontology;

namespace ScOWL.Api;

[TestClass]
public sealed class ScOWLClientTests
{
    [TestMethod]
    public async Task RunAsync_Status_ReturnsTheOutput()
    {
        ScOWLResult result = await ScOWLClients.CreateDefault().RunAsync(["status"]);

        Assert.AreEqual(new ScOWLResult(ScOWLExitCodes.Success, ProjectStatus.Message + Environment.NewLine, string.Empty), result);
    }

    [TestMethod]
    public async Task RunAsync_ExplainATextValueWithoutReflection_ShowsTheSqlAndTheValue()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("scowl");
        try
        {
            string ontology = Path.Combine(folder.FullName, "shop.ttl");
            await File.WriteAllTextAsync(ontology, """
                @prefix ex: <http://example.com/> . @prefix rr: <http://www.w3.org/ns/r2rml#> .
                ex:S rr:logicalTable [ rr:tableName "Store" ] ; rr:subjectMap [ rr:template "x:/{ID}" ] ;
                    rr:predicateObjectMap [ rr:predicate ex:name ; rr:objectMap [ rr:column "Name" ] ] .
                """);

            // An empty file is an empty SQLite database, and nothing is run in it.
            string database = Path.Combine(folder.FullName, "shop.db");
            await File.WriteAllBytesAsync(database, []);
            const string Question = """SELECT ?s { ?s <http://example.com/name> ?name FILTER(?name = "Bill's \"Bikes\"\nHill") }""";

            ScOWLResult result = await ScOWLClients.CreateDefault().RunAsync(
                ["explain", "--ontology", ontology, "--database", "sqlite", "--connection", database, "--query", Question]);

            Assert.AreEqual(ScOWLExitCodes.Success, result.ExitCode, result.StandardError);
            Assert.Contains("SELECT", result.StandardOutput);
            Assert.Contains("-- 1: \"Bill's \\\"Bikes\\\"\\nHill\"" + Environment.NewLine, result.StandardOutput);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [TestMethod]
    public async Task RunAsync_UnknownCommand_ReturnsTheErrorInsteadOfThrowing()
    {
        ScOWLResult result = await ScOWLClients.CreateDefault().RunAsync(["nonsense"]);

        Assert.AreEqual(ScOWLExitCodes.UsageError, result.ExitCode);
        Assert.AreEqual(string.Empty, result.StandardOutput);
        Assert.Contains("unknown command 'nonsense'", result.StandardError);
    }

    [TestMethod]
    public async Task RunAsync_StandardInput_ReachesTheCommand()
    {
        ScOWLClient client = new([new EchoCommand()]);

        ScOWLResult result = await client.RunAsync(["echo"], "Which customers ordered?");

        Assert.AreEqual("Which customers ordered?", result.StandardOutput);
    }

    [TestMethod]
    public async Task RunAsync_AlreadyCancelled_Throws()
    {
        CancellationToken cancelled = new(canceled: true);

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            () => ScOWLClients.CreateDefault().RunAsync(["status"], cancellationToken: cancelled));
    }

    private sealed class EchoCommand : IScOWLCommand
    {
        public string Name => "echo";

        public string Summary => "Write standard input to standard output";

        public int Run(ScOWLInvocation invocation)
        {
            invocation.Output.Write(invocation.Input.ReadToEnd());
            return ScOWLExitCodes.Success;
        }
    }
}
