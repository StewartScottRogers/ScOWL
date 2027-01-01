using System.Text.Json;
using System.Text.Json.Nodes;

namespace ScOWL.Mcp;

/// <summary>A tool that an AI agent can call. It stands for one ScOWL command.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Description">What it does, for the agent.</param>
/// <param name="Parameter">The one text that it takes.</param>
/// <param name="ParameterDescription">What that text is.</param>
/// <param name="IsRequired">Whether the text must be there.</param>
/// <param name="CreateCommandLine">Makes the command line from the text.</param>
internal sealed record McpTool(
    string Name,
    string Description,
    string Parameter,
    string ParameterDescription,
    bool IsRequired,
    Func<string?, IReadOnlyList<string>> CreateCommandLine)
{
    // Says what does not fit the input schema, so that the agent can put it right. An unknown name comes first,
    // because a misspelled one is also why the right one is missing.
    internal string? FindProblem(JsonObject arguments)
    {
        string[] unknown = arguments.Select(argument => argument.Key).Where(key => key != Parameter).ToArray();
        if (unknown.Length > 0)
        {
            return $"There is no argument '{string.Join("' or '", unknown)}'. '{Name}' takes only '{Parameter}'.";
        }

        if (!arguments.TryGetPropertyValue(Parameter, out JsonNode? value))
        {
            return IsRequired ? $"'{Parameter}' is missing." : null;
        }

        JsonValueKind kind = value?.GetValueKind() ?? JsonValueKind.Null;
        return kind == JsonValueKind.String ? null : $"'{Parameter}' must be a string, not {Describe(kind)}.";
    }

    private static string Describe(JsonValueKind kind) => kind switch
    {
        JsonValueKind.Object => "an object",
        JsonValueKind.Array => "an array",
        JsonValueKind.Number => "a number",
        JsonValueKind.True or JsonValueKind.False => "a boolean",
        _ => "null",
    };

    internal JsonObject ToJson() => new()
    {
        ["name"] = Name,
        ["description"] = Description,
        ["inputSchema"] = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                [Parameter] = new JsonObject { ["type"] = "string", ["description"] = ParameterDescription },
            },
            ["required"] = IsRequired ? new JsonArray(Parameter) : new JsonArray(),
            ["additionalProperties"] = false,
        },
        ["annotations"] = new JsonObject { ["readOnlyHint"] = true },
    };
}
