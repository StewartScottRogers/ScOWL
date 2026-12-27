using ScOWL.Command.Abstractions;

namespace ScOWL.Composition;

/// <summary>Every ScOWL command. A command added here reaches both the console and the API.</summary>
public static class CommandCatalogue
{
    /// <summary>Gets every command, in the order <c>scowl --help</c> lists them.</summary>
    public static IReadOnlyList<IScOWLCommand> All { get; } =
    [
        new StatusCommand(),
    ];
}
