using System.Text;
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
        // Windows still gives consoles and pipes an old character set that would turn names such as Łukasz into question marks.
        Encoding originalEncoding = System.Console.OutputEncoding;
        System.Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        try
        {
            ScOWLInvocation invocation = new(args, System.Console.In, System.Console.Out, System.Console.Error, CancellationToken.None);
            return ScOWLCli.Run(CommandCatalogue.All, invocation);
        }
        finally
        {
            System.Console.OutputEncoding = originalEncoding;
        }
    }
}
