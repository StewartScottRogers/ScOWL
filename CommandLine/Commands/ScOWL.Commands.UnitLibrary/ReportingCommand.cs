using ScOWL.Command.Abstractions;
using ScOWL.Foundation;

namespace ScOWL.Commands;

/// <summary>A command that reports its problems in the same way as the others.</summary>
public abstract class ReportingCommand : IScOWLCommand
{
    /// <inheritdoc/>
    public abstract string Name { get; }

    /// <inheritdoc/>
    public abstract string Summary { get; }

    /// <inheritdoc/>
    public int Run(ScOWLInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        try
        {
            return RunAndThrow(invocation);
        }
        catch (UsageException exception)
        {
            invocation.Error.WriteLine($"scowl {Name}: {exception.Message}");
            return ScOWLExitCodes.UsageError;
        }
        catch (ScOWLException exception)
        {
            invocation.Error.WriteLine($"scowl {Name}: {exception.Message}");
            return ScOWLExitCodes.Failure;
        }
    }

    /// <summary>Does the command's work. A <see cref="ScOWLException"/> becomes a message and an exit code.</summary>
    /// <param name="invocation">The arguments and streams.</param>
    /// <returns>The exit code.</returns>
    protected abstract int RunAndThrow(ScOWLInvocation invocation);

    /// <summary>Writes a warning, which changes neither the output nor the exit code.</summary>
    /// <param name="invocation">The streams.</param>
    /// <param name="message">What to say.</param>
    protected void Warn(ScOWLInvocation invocation, string message)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        invocation.Error.WriteLine($"scowl {Name}: warning: {message}");
    }
}
