# Audit findings

A finding is something wrong in ScOWL that was found by checking it: a wrong answer, a security fault, a test that proves nothing, or a document that is not true. Each one is a file in `Audit/Findings`, and a card on the Audit tab of the [live task board](https://stewartscottrogers.github.io/ScOWL/board/#audit). Everything written here is public.

The file is named `AF-0001-a-few-words.md`, with the next free number, and starts like this:

```
---
title: One sentence that says what is wrong
status: proposed
area: code, tests, security, documents, or ontologies
severity: High, Medium or Low
tasks:
---
```

Below that, say how anybody can see it: the command, what happened and what was expected.

| Status | Means |
|---|---|
| `proposed` | Waits for Stewart |
| `accepted` | Will be fixed. `tasks` names the tasks that do it, such as `BL-030, BL-031`. When they are all done, the board shows that a new check is due |
| `deferred` | Later |
| `blocked` | Waits for something else |
| `rejected` | Will not be fixed. Say why |
| `closed` | Checked again after the fix, and gone |

A status changes through a pull request, like everything on `master`.

## Try a finding yourself

[`Trial`](Trial) holds the small ontology and the SQLite database that the findings use. Every question in them begins with `PREFIX e: <http://e/>`:

```
sqlite3 trial.db < Audit/Trial/trial.sql
scowl ask --ontology Audit/Trial/trial.ttl --database sqlite --connection trial.db --query "PREFIX e: <http://e/> SELECT ?x WHERE { ?i e:n ?x }"
```

## Checks so far

**2026-12-30, version 0.4.0-preview.2 from nuget.org.** Nine findings.

- **Covered:** answers to about 35 questions whose right answer is known, very long and deeply nested questions and files, XML that names other files or grows without end, broken input to the MCP server, keys in SQLite and SQL Server, packages with known faults (none), a search for tests without a check (none), the workflows, and the README's statements about calculating, refusing and the book.
- **Not covered:** a reading of every line of code, the other databases, the network protocols of PostgreSQL, MySQL, MariaDB and Firebird against a hostile server, speed, macOS and Linux, and the rest of the README.
