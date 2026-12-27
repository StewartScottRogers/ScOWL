using System.Text.Json.Nodes;

namespace ScOWL.Mcp;

/// <summary>A request that gets an error as its answer.</summary>
internal sealed class McpException(int code, string message, JsonObject? details = null) : Exception(message)
{
    internal int Code { get; } = code;

    internal JsonObject? Details { get; } = details;
}
