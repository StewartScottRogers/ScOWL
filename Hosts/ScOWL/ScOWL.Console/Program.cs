using ScOWL.Cli;
using ScOWL.Command.Abstractions;
using ScOWL.Composition;

namespace ScOWL.Console;

/// <summary>The <c>scowl</c> executable.</summary>
public static class Program
{
    /// <summary>Runs one <c>scowl</c> command line against the process's standard streams.</summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The exit code.</returns>
    public static int Main(string[] args)
    {
        ScOWLInvocation invocation = new(args, System.Console.In, System.Console.Out, System.Console.Error, CancellationToken.None);
        return ScOWLCli.Run(CommandCatalogue.All, invocation);
    }
}
