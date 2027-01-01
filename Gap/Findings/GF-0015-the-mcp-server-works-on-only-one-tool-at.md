---
title: The MCP server works on only one tool at a time
status: proposed
area: MCP
severity: Medium
tasks:
---

**Question:** while a slow `ask` runs, can the agent still call `describe`?

**How to see it:** send `ask` with LONG, then `describe`, then `ping`.

**What happened:** `ping` was answered at once. `describe` got no answer for about 20 s, until the long question was cancelled. Only one query was active in the database. The README says "It works on one tool at a time".

**What was expected:** quick tools, and other questions, are answered while one runs, up to a stated number at once.

**What the standard says:** JSON-RPC requests carry ids, so answers may come in any order. MCP does not require a server to run calls at the same time.

**Who would miss it:** agents that send tool calls in parallel, and anyone whose slow question holds up the `describe` or `explain` that would help to fix it. A client's own timeout also runs while its call waits in the queue.

LONG stands for this question, run over a table `n` of 3,000 rows:

```
PREFIX ex: <http://example.com/> SELECT (COUNT(*) AS ?c) { ?a ex:v ?x . ?b ex:v ?y . ?d ex:v ?z FILTER(?x+?y+?z < 0) }
```
