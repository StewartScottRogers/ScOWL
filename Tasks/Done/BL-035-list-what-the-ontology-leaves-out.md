---
id: BL-035
title: List what the ontology leaves out
priority: Normal
assignee: Claude
depends-on: []
touches: [CommandLine, Mapping, Hosts/Mcp]
created: 2026-12-30
completed: 2026-12-30
---
# BL-035: List what the ontology leaves out

## Goal

`scowl coverage` lists the tables and columns of a database that no ontology file names.

## Context

ScOWLy asked for four commands, and Stewart approved all of them on 2026-12-31: `explain`, `draft`, `test` and `coverage`. `check` goes from the files to the database. This is the other way.

## Acceptance criteria

- [x] It lists each table that is not linked, and each column that is not linked of a table that is, and says how many of all columns are linked.
- [x] The exit code is 0 when something is left out, because that is no mistake.
- [x] It leaves out the tables that belong to the database program itself.
- [x] `scowl-mcp` has it as a read-only tool.
- [x] The README describes the command, with an example that was run.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: b6f40834 de0296d9 6a0b6b59 17cb38cb 80c911de.
- 2026-12-30: Doing -> Done. scowl coverage lists the tables and columns that no link uses, for the whole database or one table. Tried on four of ScOWL-Wisdom's databases, on PostgreSQL and SQL Server.
