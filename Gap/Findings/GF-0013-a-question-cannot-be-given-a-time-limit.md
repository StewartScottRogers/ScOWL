---
title: A question cannot be given a time limit
status: accepted
area: databases
severity: High
tasks: BL-063
---

**Question:** can I say that a question must stop after so many seconds?

**How to see it:** `scowl ask ... --query "<LONG>" --timeout 5`

**What happened:** exit 2, "unknown option '--timeout'. It takes --ontology, --database, --connection, --query, --query-file, --format, --most-answers." A PostgreSQL connection with `Options=-c statement_timeout=5000` or `Command Timeout=5` is refused too: "It knows Host, Port, Database, Username, Password and SslMode."

**What was expected:** an option on `ask`, `test` and `scowl-mcp` that stops the question in the database and says that the time ran out.

**What the standard says:** MCP 2026-07-28, Cancellation, says implementations SHOULD set timeouts for the requests they send and "SHOULD always enforce a maximum timeout". That binds the sender, here the agent, and not ScOWL. PostgreSQL has `statement_timeout`, MySQL `max_execution_time`, MariaDB `max_statement_time`, and ODBC a query timeout.

**Who would miss it:** scripts, scheduled `scowl test` runs, and owners of a shared database who cannot rely on each agent to cancel. A limit set on the database role may work as a way round; I did not try it.

LONG stands for this question, run over a table `n` of 3,000 rows:

```
PREFIX ex: <http://example.com/> SELECT (COUNT(*) AS ?c) { ?a ex:v ?x . ?b ex:v ?y . ?d ex:v ?z FILTER(?x+?y+?z < 0) }
```
