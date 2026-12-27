namespace ScOWL.Commands;

/// <summary>The arguments of a command: options, which each take a value, and the rest.</summary>
internal sealed class CommandOptions
{
    private readonly ILookup<string, string> _options;

    private CommandOptions(ILookup<string, string> options, IReadOnlyList<string> others)
    {
        _options = options;
        Others = others;
    }

    /// <summary>Gets the arguments that belong to no option.</summary>
    internal IReadOnlyList<string> Others { get; }

    internal static CommandOptions Parse(IReadOnlyList<string> arguments, params string[] known)
    {
        List<(string Name, string Value)> options = [];
        List<string> others = [];
        for (int index = 0; index < arguments.Count; index++)
        {
            string argument = arguments[index];
            if (!argument.StartsWith("--", StringComparison.Ordinal))
            {
                others.Add(argument);
                continue;
            }

            if (!known.Contains(argument))
            {
                throw new UsageException($"unknown option '{argument}'. It takes {string.Join(", ", known)}.");
            }

            if (index + 1 == arguments.Count)
            {
                throw new UsageException($"{argument} needs a value.");
            }

            options.Add((argument, arguments[++index]));
        }

        return new CommandOptions(options.ToLookup(option => option.Name, option => option.Value), others);
    }

    internal IReadOnlyList<string> All(string name) => [.. _options[name]];

    internal string? Optional(string name)
    {
        string[] values = [.. _options[name]];
        return values.Length > 1 ? throw new UsageException($"{name} can be given only once.") : values.FirstOrDefault();
    }

    internal string Required(string name) => Optional(name) ?? throw new UsageException($"{name} is missing.");
}
