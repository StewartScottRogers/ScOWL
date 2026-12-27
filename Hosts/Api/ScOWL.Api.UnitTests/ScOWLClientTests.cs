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
