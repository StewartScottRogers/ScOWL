---
title: Ending ScOWL does not stop its question in a database server
status: accepted
area: databases
severity: High
tasks: BL-061
---

**Question:** if I press Ctrl+C, or my agent closes the MCP server, does the database stop working?

**How to see it:** start `scowl ask ... --query "<LONG>"`, send Ctrl+Break after 5 s, then look at the server's list of sessions.

**What happened:** `scowl` ended (exit `0xC000013A`) after writing only the header line. 30 s later the `SELECT COUNT(*)` was still running, on PostgreSQL 18 (`pg_stat_activity`) and on MySQL 8.4 (`processlist`). It also kept running in PostgreSQL after `scowl-mcp` was killed, following a close of its input.

**What was expected:** Ctrl+C and closing the input cancel the question as `notifications/cancelled` does, and the query ends in the database.

**What the standard says:** MCP stdio, Shutdown: the client closes the input and the server SHOULD exit promptly. PostgreSQL has a cancel request, and MySQL `KILL QUERY`. ScOWL already uses both when a question is cancelled.

**Who would miss it:** everyone who gives up on a slow question on the command line, and database administrators who find the queries left behind. A forced kill cannot be caught, so that case would need help from the server, such as PostgreSQL's `client_connection_check_interval`.

LONG stands for this question, run over a table `n` of 3,000 rows:

```
PREFIX ex: <http://example.com/> SELECT (COUNT(*) AS ?c) { ?a ex:v ?x . ?b ex:v ?y . ?d ex:v ?z FILTER(?x+?y+?z < 0) }
```
