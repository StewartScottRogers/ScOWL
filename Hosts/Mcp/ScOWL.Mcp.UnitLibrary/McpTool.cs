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
        },
        ["annotations"] = new JsonObject { ["readOnlyHint"] = true },
    };
}
