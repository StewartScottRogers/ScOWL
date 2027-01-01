---
title: The MCP server reports no progress on a long question
status: proposed
area: MCP
severity: Low
tasks:
---

**Question:** can an agent see that a long question is still being worked on?

**How to see it:** send `ask` with LONG and `"_meta": {"progressToken": "t1"}`.

**What happened:** no `notifications/progress` arrived in about 27 s, until the call was cancelled.

**What was expected:** a notification from time to time, such as the seconds that have passed or the rows read so far.

**What the standard says:** MCP Progress: a server MAY send them, so leaving them out is allowed. A client MAY restart its timeout when one arrives.

**Who would miss it:** agents whose client times out on a question that would have finished, and people watching it. A database that is still counting gives no share done, so there would be no total.

LONG stands for this question, run over a table `n` of 3,000 rows:

```
PREFIX ex: <http://example.com/> SELECT (COUNT(*) AS ?c) { ?a ex:v ?x . ?b ex:v ?y . ?d ex:v ?z FILTER(?x+?y+?z < 0) }
```
