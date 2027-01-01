---
title: When the server cannot be told to stop, a cancelled question runs on, and on Windows ScOWL waits two more minutes
status: accepted
area: code
severity: Medium
tasks: BL-059
---

On MySQL 8.4, with a table `Item` of 20,000 rows:

```sql
CREATE USER 'one'@'%' IDENTIFIED BY 'pw' WITH MAX_USER_CONNECTIONS 1;
GRANT SELECT ON shop.* TO 'one'@'%';
```

Start `scowl-mcp` with `--database mysql` as that user. Call `ask` with `SELECT (COUNT(*) AS ?t) WHERE { ?a e:n ?x . ?b e:n ?y . ?c e:n ?z }`. After 4 seconds send `notifications/cancelled`, then call `ask` again.

- **Happened:**
  - The first question was still in `information_schema.processlist` after the cancellation, and also after `scowl-mcp` had ended. It had run for 577 seconds when I last looked, and then I killed it.
  - The second call was answered only at 127 seconds, with "User 'one' has exceeded the 'max_user_connections' resource".
  - With a user without the limit, the question stopped and the next one was answered.
- **Expected:** the question stops, or ScOWL says that it could not stop it. ScOWL lets the next call through at once.

The README says "An agent can cancel a question, and the database then stops working on it."

`KILL QUERY` needs a second sign-in. When that fails, `ServerSocket.StopWhenCancelled` shuts the socket down, "so that nobody waits for an answer". On Windows this does not end a waiting receive. A plain test with two local sockets shows it: `shutdown(SHUT_RDWR)` at 2 seconds, and `recv` fails only at 122 seconds.

MariaDB was not tried. PostgreSQL with `CONNECTION LIMIT 1` stopped correctly.
