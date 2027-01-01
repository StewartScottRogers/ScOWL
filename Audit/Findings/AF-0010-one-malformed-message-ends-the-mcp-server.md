---
title: One malformed message ends the MCP server
status: accepted
area: code
severity: Medium
tasks: BL-058
---

Send one of these lines, then a `ping`:

```
{"jsonrpc":"2.0","id":1,"method":"ping","method":"ping"}
{"jsonrpc":"2.0","id":1,"method":"ping","a":1,"a":2}
{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":1,"requestId":1}}
{"jsonrpc":"2.0","id":1,"method":"\ud800"}
{"jsonrpc":"2.0","method":"notifications/cancelled","params":{"requestId":"\ud800"}}
{"jsonrpc":"2.0","id":"\ud800","method":"tools/call","params":{"name":"describe","arguments":{}}}
```

- **Happened:** `Unhandled exception` (`ArgumentException` or `InvalidOperationException`) and exit code 3762504530. The `ping` is not answered.
- **Expected:** an error for that message, and the server goes on. The comment in `McpServer.cs` says "One bad message must not end the server".

This is new in 0.4.0-preview.7 for the first five lines. Preview.6, built the same way, answers an error or ignores them, and then answers the `ping`. The sixth line ends preview.6 too.

`CancellableCalls.Take` reads the members of a message on the reading thread, before and outside the `try` in `Answer`. A well-behaved client does not send such lines.
