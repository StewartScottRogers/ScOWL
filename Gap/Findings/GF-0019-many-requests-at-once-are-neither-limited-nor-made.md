---
title: Many requests at once are neither limited nor made to wait for a connection
status: proposed
area: API
severity: Low
tasks:
---

**Question:** can my service send ScOWL more questions than the database login allows connections?

**How to see it:** make a PostgreSQL role with `CONNECTION LIMIT 5`, and call `RunAsync` 20 times at once with it.

**What happened:** 8 were answered and 12 failed with `too many connections for role "lim"`. Without that limit, 300 short questions at once and 150 of one to three seconds were all answered. `RunAsync` also hands back its task only when the work is done (15,044 ms in the paused-server test), so it holds the caller's thread. Its result is the whole output as one text.

**What was expected:** a way to keep the connections open, or to limit them so that further questions wait; a `RunAsync` that does not hold the thread; and answers that can be read one at a time.

**What the standard says:** no standard requires it. Database client libraries commonly pool connections (ODBC does, and so do Npgsql and SqlClient), and .NET's `Async` methods are expected to return before the work ends.

**Who would miss it:** web services and other hosts that embed `ScOWL.Api`.
