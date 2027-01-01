using System.Text;
using ScOWL.Cli;
using ScOWL.Command.Abstractions;
using ScOWL.Composition;

namespace ScOWL.Console;

/// <summary>The <c>scowl</c> executable.</summary>
public static class Program
{
    // The exit codes that a program ended by Ctrl+C has anyway, so that scripts see no difference.
    private const int InterruptedOnWindows = unchecked((int)0xC000013A);
    private const int InterruptedElsewhere = 128 + 2;

    // A command that does not watch for Ctrl+C is ended after this.
    private static readonly TimeSpan TimeToStop = TimeSpan.FromSeconds(2);

    /// <summary>Runs one <c>scowl</c> command line against the process's standard streams.</summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The exit code.</returns>
    public static int Main(string[] args)
    {
        // Windows still gives consoles and pipes an old character set that would turn names such as Łukasz into question marks.
        Encoding originalEncoding = System.Console.OutputEncoding;
        System.Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        // Neither is disposed, because a press of Ctrl+C that comes late can still use them.
        CancellationTokenSource cancellation = new();
        TaskCompletionSource ended = new();

        // Ctrl+C and Ctrl+Break first ask the command to stop, which also stops the question in the database.
        // A second press, or a command that goes on, ends the program as usual.
        void Stop(object? sender, ConsoleCancelEventArgs press)
        {
            if (!cancellation.IsCancellationRequested)
            {
                cancellation.Cancel();
                press.Cancel = ended.Task.Wait(TimeToStop);
            }
        }

        int interrupted = OperatingSystem.IsWindows() ? InterruptedOnWindows : InterruptedElsewhere;
        System.Console.CancelKeyPress += Stop;
        try
        {
            ScOWLInvocation invocation = new(args, System.Console.In, System.Console.Out, System.Console.Error, cancellation.Token);
            int exitCode = ScOWLCli.Run(CommandCatalogue.All, invocation);
            return cancellation.IsCancellationRequested ? interrupted : exitCode;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            System.Console.Error.WriteLine("scowl: stopped.");
            return interrupted;
        }
        finally
        {
            System.Console.CancelKeyPress -= Stop;
            System.Console.OutputEncoding = originalEncoding;
            ended.SetResult();
        }
    }
}
