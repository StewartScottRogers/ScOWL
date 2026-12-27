namespace ScOWL.Command.Abstractions;

/// <summary>One ScOWL subcommand, such as <c>scowl status</c>.</summary>
public interface IScOWLCommand
{
    /// <summary>Gets the subcommand name typed after <c>scowl</c>, such as <c>status</c>.</summary>
    string Name { get; }

    /// <summary>Gets the one-line description shown by <c>scowl --help</c>.</summary>
    string Summary { get; }

    /// <summary>Runs the subcommand.</summary>
    /// <param name="invocation">The arguments after the subcommand name, and the standard streams.</param>
    /// <returns>The exit code.</returns>
    int Run(ScOWLInvocation invocation);
}
