---
title: Only the run of a question can be cancelled, not connecting or the other commands
status: proposed
area: API
severity: Low
tasks:
---

**Question:** does my `CancellationToken` stop whatever ScOWL is doing?

**How to see it:** call `ScOWLClient.RunAsync` with a token that is cancelled shortly after the start.

**What happened:** a running `ask` on PostgreSQL stopped (cancelled at 3,000 ms, ended at 3,070 ms). With the server paused, `ask` cancelled at 2,000 ms ended at 15,044 ms. `coverage`, `draft`, `check` and `explain` cancelled at 1 ms ran to the end; each took under 0.1 s here.

**What was expected:** connecting, signing in, reading the tables and keys, and every command stop soon after the token is cancelled.

**What the standard says:** in .NET, an operation that takes a token ends with `OperationCanceledException` soon after it is cancelled. MCP says a server SHOULD stop processing a cancelled request.

**Who would miss it:** programs with a request deadline, mostly when a server is unreachable or a database has very many tables. I did not time the other commands on a large database.
