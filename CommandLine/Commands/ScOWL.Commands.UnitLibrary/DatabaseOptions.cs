using ScOWL.Databases.Abstractions;
using ScOWL.Foundation;

namespace ScOWL.Commands;

/// <summary>Opens the database that a command line names.</summary>
internal static class DatabaseOptions
{
    internal const string DatabaseOption = "--database";
    internal const string ConnectionOption = "--connection";
    internal const string ConnectionVariable = "SCOWL_CONNECTION";

    internal static IDatabaseSession Open(CommandOptions options, IReadOnlyList<IDatabaseProvider> providers, Func<string, string?> readVariable, CancellationToken cancellationToken)
    {
        string name = options.Required(DatabaseOption);
        IDatabaseProvider provider = providers.FirstOrDefault(candidate => candidate.Name == name)
            ?? throw new UsageException($"unknown database '{name}'. Supported: {string.Join(", ", providers.Select(candidate => candidate.Name))}.");
        string connection = options.Optional(ConnectionOption)
            ?? readVariable(ConnectionVariable)
            ?? throw new UsageException($"{ConnectionOption} is missing. To keep a password off the command line, set the variable {ConnectionVariable} instead.");
        try
        {
            return provider.Open(connection, cancellationToken);
        }
        catch (DatabaseException exception)
        {
            throw new ScOWLException($"The {name} database cannot be opened: {exception.Message}", exception);
        }
    }
}
