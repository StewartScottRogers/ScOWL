using ScOWL.Command.Abstractions;
using ScOWL.Ontology;

namespace ScOWL.Console;

// The process has one standard output and one standard error, so these tests cannot run side by side.
[TestClass]
[DoNotParallelize]
public sealed class ProgramTests
{
    [TestMethod]
    public void Main_Status_WritesToStandardOutput()
    {
        (int exitCode, string output, string error) = RunMain("status");

        Assert.AreEqual(ScOWLExitCodes.Success, exitCode);
        Assert.AreEqual(ProjectStatus.Message + Environment.NewLine, output);
        Assert.AreEqual(string.Empty, error);
    }

    [TestMethod]
    public void Main_UnknownCommand_WritesToStandardError()
    {
        (int exitCode, string output, string error) = RunMain("nonsense");

        Assert.AreEqual(ScOWLExitCodes.UsageError, exitCode);
        Assert.AreEqual(string.Empty, output);
        Assert.Contains("unknown command 'nonsense'", error);
    }

    private static (int ExitCode, string Output, string Error) RunMain(params string[] arguments)
    {
        TextWriter originalOutput = System.Console.Out;
        TextWriter originalError = System.Console.Error;
        using StringWriter output = new();
        using StringWriter error = new();
        try
        {
            System.Console.SetOut(output);
            System.Console.SetError(error);
            int exitCode = Program.Main(arguments);
            return (exitCode, output.ToString(), error.ToString());
        }
        finally
        {
            System.Console.SetOut(originalOutput);
            System.Console.SetError(originalError);
        }
    }
}
