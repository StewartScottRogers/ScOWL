---
title: A cancelled MCP call goes on unless the question's own SQL is running
status: accepted
area: code
severity: Medium
tasks: BL-060
---

Start a listener on `127.0.0.1` that stands in for PostgreSQL, and use `--database postgresql` with `SslMode=disable`.

1. **A call cancelled while it waits for its turn still runs.** The listener accepts and says nothing. Call `ask` (id 1). Call `ask` (id 2) and cancel 2 at once. Call `describe` (id 3).
   - **Happened:** the listener got a second connection, for the cancelled call, at 15.6 s. `describe` was answered at 30.6 s.
   - **Expected:** one connection, and an answer at about 15 s.
2. **`coverage` and `draft` cannot be cancelled, and neither can `ask` before its query.** With the same silent listener, cancel after 1 s. The next tool is answered only after the 15-second connection timeout.
3. **Reading the columns has no end.** The listener completes the sign-in (`AuthenticationOk`, `BackendKeyData`, `ReadyForQuery`) and then says nothing. Call `ask` or `coverage`, cancel after 2 s, and call `describe`.
   - **Happened:** no answer in 45 s, for both. The listener got the column query and no cancel request.
   - **Expected:** the call stops, and `describe` is answered.

Every session reads columns and keys with `CancellationToken.None`. Only `ask` and `test` pass their token to a command's queries, and `test` is not an MCP tool. A catalog query that waits for a lock on a real server would behave like case 3. I did not try that on a real server.
