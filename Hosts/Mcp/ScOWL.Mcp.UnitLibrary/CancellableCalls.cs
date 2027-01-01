using System.Text.Json.Nodes;

namespace ScOWL.Mcp;

/// <summary>The tool calls that wait or run, so that an agent can cancel them. Any thread may use it.</summary>
internal sealed class CancellableCalls
{
    /// <summary>The method that runs a tool.</summary>
    internal const string Method = "tools/call";

    private const string Cancelled = "notifications/cancelled";

    private readonly Lock _gate = new();
    private readonly Dictionary<string, CancellationTokenSource> _calls = [];

    /// <summary>Remembers each tool call of a line, and cancels what the line says to cancel.</summary>
    /// <param name="content">One message, or several of them.</param>
    /// <returns>Whether the line calls a tool.</returns>
    internal bool Take(JsonNode? content)
    {
        bool hasCall = false;
        foreach (JsonObject message in (content as JsonArray ?? Enumerable.Repeat(content, 1)).OfType<JsonObject>())
        {
            string? method = message["method"] is JsonValue value && value.TryGetValue(out string? text) ? text : null;
            if (method == Method && message.TryGetPropertyValue("id", out JsonNode? id))
            {
                hasCall = true;
                Remember(id);
            }
            else if (method == Cancelled && message["params"] is JsonObject parameters && parameters.TryGetPropertyValue("requestId", out JsonNode? requestId))
            {
                Cancel(requestId);
            }
        }

        return hasCall;
    }

    /// <summary>Cancels every call that waits or runs.</summary>
    /// <returns>Whether there was one.</returns>
    internal bool CancelAll()
    {
        lock (_gate)
        {
            foreach (CancellationTokenSource call in _calls.Values)
            {
                call.Cancel();
            }

            return _calls.Count > 0;
        }
    }

    /// <summary>Finds what says that a call was cancelled.</summary>
    internal CancellationToken Find(JsonNode? id)
    {
        lock (_gate)
        {
            return _calls.TryGetValue(KeyOf(id), out CancellationTokenSource? call) ? call.Token : CancellationToken.None;
        }
    }

    /// <summary>Forgets a call that has ended.</summary>
    internal void Forget(JsonNode? id, CancellationToken cancellation)
    {
        lock (_gate)
        {
            if (_calls.TryGetValue(KeyOf(id), out CancellationTokenSource? call) && call.Token == cancellation)
            {
                _calls.Remove(KeyOf(id));
                call.Dispose();
            }
        }
    }

    // An agent must not use the same id twice at once. If one does, the second call cannot be cancelled.
    private void Remember(JsonNode? id)
    {
        lock (_gate)
        {
            CancellationTokenSource call = new();
            if (!_calls.TryAdd(KeyOf(id), call))
            {
                call.Dispose();
            }
        }
    }

    // It is too late for a call that has ended already, and that is no fault.
    private void Cancel(JsonNode? id)
    {
        lock (_gate)
        {
            if (_calls.TryGetValue(KeyOf(id), out CancellationTokenSource? call))
            {
                call.Cancel();
            }
        }
    }

    // The number 1 and the text "1" are different ids.
    private static string KeyOf(JsonNode? id) => id?.ToJsonString() ?? "null";
}
