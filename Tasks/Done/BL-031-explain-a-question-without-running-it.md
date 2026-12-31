---
id: BL-031
title: Explain a question without running it
priority: High
assignee: Claude
depends-on: []
touches: [CommandLine, Query, Databases, Hosts/Mcp]
created: 2026-12-30
completed: 2026-12-30
---
# BL-031: Explain a question without running it

## Goal

`scowl explain` shows what a question becomes, and what is suspicious about it, without asking the database for any answer.

## Context

ScOWLy asked for four commands, and Stewart approved all of them on 2026-12-31: `explain`, `draft`, `test` and `coverage`. This is the first. A misspelled variable inside `MINUS` gives a wrong answer with exit code 0 today, and nobody can see the SQL.

## Acceptance criteria

- [x] `scowl explain` takes the options of `scowl ask` that choose the ontology, the database and the question, and writes the SQL and the values sent beside it to standard output.
- [x] A test shows that it runs no SQL of the question: it reads only the names and types of the columns.
- [x] It warns about a variable that is mentioned only once and is not in `SELECT`, and about a `MINUS` that shares no variable with what stands before it. A test has a misspelled variable inside `MINUS`.
- [x] A question without such a mistake gives no such warning.
- [x] `scowl-mcp` has it as a read-only tool.
- [x] The README describes the command, with an example that was run.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b381528d 9e224d1a f66befb1 10b900e5 17cb38cb 80c911de.
- 2026-12-30: Doing -> Done. scowl explain shows the SQL and its values on all eight databases without running it, and warns about a misspelled variable, also in MINUS. Agents have it as a tool.
