using ScOWL.Command.Abstractions;

namespace ScOWL.Cli;

/// <summary>The top level of the <c>scowl</c> command line: help, version, and running a subcommand.</summary>
public static class ScOWLCli
{
    /// <summary>The version <c>scowl --version</c> reports.</summary>
    public const string Version = "0.4.0-preview.1";

    /// <summary>Runs one <c>scowl</c> command line. With no arguments it prints the help.</summary>
    /// <param name="commands">Every available command.</param>
    /// <param name="invocation">The whole command line after <c>scowl</c>, and the standard streams.</param>
    /// <returns>The exit code.</returns>
    public static int Run(IReadOnlyList<IScOWLCommand> commands, ScOWLInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(invocation);

        string firstArgument = invocation.Arguments.Count == 0 ? "--help" : invocation.Arguments[0];
        return firstArgument switch
        {
            "--help" or "-h" => WriteHelp(commands, invocation.Output),
            "--version" => WriteVersion(invocation.Output),
            _ => RunCommand(commands, firstArgument, invocation),
        };
    }

    private static int RunCommand(IReadOnlyList<IScOWLCommand> commands, string commandName, ScOWLInvocation invocation)
    {
        IScOWLCommand? command = commands.FirstOrDefault(candidate => candidate.Name == commandName);
        if (command is null)
        {
            invocation.Error.WriteLine($"scowl: unknown command '{commandName}'. Run 'scowl --help' for the list of commands.");
            return ScOWLExitCodes.UsageError;
        }

        string[] commandArguments = invocation.Arguments.Skip(1).ToArray();
        return command.Run(invocation with { Arguments = commandArguments });
    }

    private static int WriteVersion(TextWriter output)
    {
        output.WriteLine($"scowl {Version}");
        return ScOWLExitCodes.Success;
    }

    private static int WriteHelp(IReadOnlyList<IScOWLCommand> commands, TextWriter output)
    {
        output.WriteLine("Usage: scowl <command> [options]");
        output.WriteLine();
        output.WriteLine("Commands:");
        int longestNameLength = commands
            .Select(command => command.Name.Length)
            .DefaultIfEmpty()
            .Max();
        foreach (IScOWLCommand command in commands)
        {
            output.WriteLine($"  {command.Name.PadRight(longestNameLength)}  {command.Summary}");
        }

        output.WriteLine();
        output.WriteLine("Options:");
        output.WriteLine("  -h, --help  Print this help");
        output.WriteLine("  --version   Print the version");
        return ScOWLExitCodes.Success;
    }
}
