using ScOWL.Command.Abstractions;

namespace ScOWL.Cli;

/// <summary>A command that writes the arguments it was given and returns a chosen exit code.</summary>
internal sealed class FakeCommand(string name, int exitCode) : IScOWLCommand
{
    public string Name => name;

    public string Summary => $"Summary of {name}";

    public int Run(ScOWLInvocation invocation)
    {
        invocation.Output.Write(string.Join('|', invocation.Arguments));
        return exitCode;
    }
}
