---
title: A thing is found by an IRI that is not its own
status: closed
area: code
severity: High
tasks: BL-029
---

ScOWL turns the IRI in a question into the value of the key, and lets the database compare it. A database takes `01` and `1` for the same number, but they make different IRIs.

```sparql
SELECT ?x WHERE { <http://e/i/01> e:n ?x }
```

- **Happened:** the answer is `1`, which belongs to `<http://e/i/1>`. So it is with `1.0`, `1e0` and `1%20` in SQLite, and with `01` and `%201` in SQL Server.
- **Expected:** no answer, because no row makes that IRI.

The same happens after a property and in `FILTER(?i = <http://e/i/01>)`. With `VALUES ?i { <http://e/i/01> }`, the answer even contains the wrong IRI. With a text as the key, SQL Server also finds `<http://e/o/DBO>` for `dbo`. The other databases were not tried.

**Checked again on 2026-12-30, after the fix:** gone. None of these IRIs finds anything now, in SQLite or in SQL Server. A test checks the same on all eight databases.
