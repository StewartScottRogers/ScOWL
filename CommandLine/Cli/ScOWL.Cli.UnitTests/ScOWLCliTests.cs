using ScOWL.Command.Abstractions;

namespace ScOWL.Cli;

[TestClass]
public sealed class ScOWLCliTests
{
    private const int FakeExitCode = 7;

    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    [TestMethod]
    [DataRow]
    [DataRow("-h")]
    [DataRow("--help")]
    public void Run_HelpRequestedOrNoArguments_ListsAlignedCommands(params string[] arguments)
    {
        int exitCode = Run(arguments);

        Assert.AreEqual(ScOWLExitCodes.Success, exitCode);
        Assert.Contains("Usage: scowl <command> [options]", _output.ToString());
        Assert.Contains("  ask       Summary of ask", _output.ToString());
        Assert.Contains("  describe  Summary of describe", _output.ToString());
        Assert.AreEqual(string.Empty, _error.ToString());
    }

    [TestMethod]
    public void Run_HelpWithNoCommands_Succeeds()
    {
        ScOWLInvocation invocation = CreateInvocation("--help");

        int exitCode = ScOWLCli.Run([], invocation);

        Assert.AreEqual(ScOWLExitCodes.Success, exitCode);
    }

    [TestMethod]
    public void Run_Version_WritesTheVersion()
    {
        int exitCode = Run("--version");

        Assert.AreEqual(ScOWLExitCodes.Success, exitCode);
        Assert.AreEqual($"scowl {ScOWLCli.Version}{Environment.NewLine}", _output.ToString());
    }

    [TestMethod]
    public void Run_KnownCommand_PassesTheRemainingArgumentsAndReturnsItsExitCode()
    {
        int exitCode = Run("describe", "Customer", "--all");

        Assert.AreEqual(FakeExitCode, exitCode);
        Assert.AreEqual("Customer|--all", _output.ToString());
    }

    [TestMethod]
    public void Run_UnknownCommand_ReportsAUsageError()
    {
        int exitCode = Run("nonsense");

        Assert.AreEqual(ScOWLExitCodes.UsageError, exitCode);
        Assert.AreEqual(string.Empty, _output.ToString());
        Assert.Contains("unknown command 'nonsense'", _error.ToString());
    }

    private int Run(params string[] arguments)
    {
        IScOWLCommand[] commands = [new FakeCommand("ask", FakeExitCode), new FakeCommand("describe", FakeExitCode)];
        return ScOWLCli.Run(commands, CreateInvocation(arguments));
    }

    private ScOWLInvocation CreateInvocation(params string[] arguments) =>
        new(arguments, TextReader.Null, _output, _error, CancellationToken.None);
}
