using ScOWL.Command.Abstractions;
using ScOWL.Commands;

namespace ScOWL.Composition;

/// <summary>Every ScOWL command. A command added here reaches both the console and the API.</summary>
public static class CommandCatalogue
{
    private static readonly DiskFileSource Files = new();

    /// <summary>Gets every command, in the order <c>scowl --help</c> lists them.</summary>
    public static IReadOnlyList<IScOWLCommand> All { get; } =
    [
        new AskCommand(ReaderCatalogue.All, Files, DatabaseCatalogue.All, Environment.GetEnvironmentVariable),
        new CheckCommand(ReaderCatalogue.All, Files, DatabaseCatalogue.All, Environment.GetEnvironmentVariable),
        new CoverageCommand(ReaderCatalogue.All, Files, DatabaseCatalogue.All, Environment.GetEnvironmentVariable),
        new DescribeCommand(ReaderCatalogue.All, Files),
        new DraftCommand(DatabaseCatalogue.All, Environment.GetEnvironmentVariable),
        new ExplainCommand(ReaderCatalogue.All, Files, DatabaseCatalogue.All, Environment.GetEnvironmentVariable),
        new StatusCommand(),
        new TestCommand(ReaderCatalogue.All, Files, DatabaseCatalogue.All, Environment.GetEnvironmentVariable),
    ];
}
