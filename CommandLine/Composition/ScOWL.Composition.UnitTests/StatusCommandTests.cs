using ScOWL.Command.Abstractions;
using ScOWL.Databases.Abstractions;
using ScOWL.Ontology;

namespace ScOWL.Composition;

[TestClass]
public sealed class StatusCommandTests
{
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    [TestMethod]
    public void Run_NoArguments_WritesTheProjectStatus()
    {
        int exitCode = Run();

        Assert.AreEqual(ScOWLExitCodes.Success, exitCode);
        Assert.AreEqual(ProjectStatus.Message + Environment.NewLine, _output.ToString());
        Assert.AreEqual(string.Empty, _error.ToString());
    }

    [TestMethod]
    public void Run_NoArguments_NamesEveryDatabase()
    {
        Run();

        string written = _output.ToString().Replace(" ", string.Empty, StringComparison.Ordinal);
        foreach (IDatabaseProvider provider in DatabaseCatalogue.All)
        {
            Assert.Contains(provider.Name, written, StringComparison.OrdinalIgnoreCase);
        }
    }

    [TestMethod]
    public void Run_UnexpectedArgument_ReportsAUsageError()
    {
        int exitCode = Run("extra");

        Assert.AreEqual(ScOWLExitCodes.UsageError, exitCode);
        Assert.AreEqual(string.Empty, _output.ToString());
        Assert.Contains("unexpected argument 'extra'", _error.ToString());
    }

    private int Run(params string[] arguments) =>
        new StatusCommand().Run(new ScOWLInvocation(arguments, TextReader.Null, _output, _error, CancellationToken.None));
}
