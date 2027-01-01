---
title: The MCP server cannot stop a question, and answers nothing while one runs
status: closed
area: code
severity: Medium
tasks: BL-044
---

Give `scowl-mcp` a table of 20,000 rows, and call `ask` with a question that joins it with itself twice without a condition:

```sparql
SELECT (COUNT(*) AS ?total) WHERE { ?a e:n ?x . ?b e:n ?y . ?c e:n ?z }
```

Then send `notifications/cancelled` for it, and a `ping`.

- **Happened:** no answer to the `ping` within 20 seconds, and the question ran on. `McpServer.cs` passes `CancellationToken.None` to the command.
- **Expected:** the question stops, and `ping` is answered.

There is no time limit for a question either, so one careless question can keep a database busy for hours.

**Checked again on 2026-12-31, after the fix:** gone. With the same question on 20,000 rows, `ping` is answered in 0.01 seconds. After `notifications/cancelled`, the question stops without an answer, and the next one is answered at once.
