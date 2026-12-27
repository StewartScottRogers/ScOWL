using ScOWL.Command.Abstractions;
using ScOWL.Ontology;

namespace ScOWL.Composition;

/// <summary><c>scowl status</c>: says how far along ScOWL is.</summary>
public sealed class StatusCommand : IScOWLCommand
{
    /// <inheritdoc/>
    public string Name => "status";

    /// <inheritdoc/>
    public string Summary => "Say how far along ScOWL is";

    /// <inheritdoc/>
    public int Run(ScOWLInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        if (invocation.Arguments.Count > 0)
        {
            invocation.Error.WriteLine($"scowl status: unexpected argument '{invocation.Arguments[0]}'. It takes none.");
            return ScOWLExitCodes.UsageError;
        }

        invocation.Output.WriteLine(ProjectStatus.Message);
        return ScOWLExitCodes.Success;
    }
}
