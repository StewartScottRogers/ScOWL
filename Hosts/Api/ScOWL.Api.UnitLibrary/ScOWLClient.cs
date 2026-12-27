using ScOWL.Cli;
using ScOWL.Command.Abstractions;

namespace ScOWL.Api;

/// <summary>Runs ScOWL command lines in-process.</summary>
/// <param name="commands">The commands the client can run.</param>
public sealed class ScOWLClient(IReadOnlyList<IScOWLCommand> commands)
{
    /// <summary>Runs one command line, such as <c>["status"]</c>, on the calling thread, and returns when it has ended.</summary>
    /// <param name="arguments">The arguments after <c>scowl</c>.</param>
    /// <param name="standardInput">Text given to the command as standard input.</param>
    /// <param name="cancellationToken">Cancels the run before it starts, and is passed to the command.</param>
    /// <returns>The exit code and both output streams.</returns>
    /// <exception cref="OperationCanceledException">The run was cancelled.</exception>
    public Task<ScOWLResult> RunAsync(IReadOnlyList<string> arguments, string standardInput = "", CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(standardInput);
        cancellationToken.ThrowIfCancellationRequested();

        using StringReader input = new(standardInput);
        using StringWriter output = new();
        using StringWriter error = new();
        ScOWLInvocation invocation = new(arguments, input, output, error, cancellationToken);
        int exitCode = ScOWLCli.Run(commands, invocation);
        return Task.FromResult(new ScOWLResult(exitCode, output.ToString(), error.ToString()));
    }
}
