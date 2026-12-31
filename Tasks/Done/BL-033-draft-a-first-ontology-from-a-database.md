---
id: BL-033
title: Draft a first ontology from a database
priority: Normal
assignee: Claude
depends-on: [BL-032]
touches: [CommandLine, Mapping, Hosts/Mcp, Databases/Sqlite]
created: 2026-12-30
completed: 2026-12-30
---
# BL-033: Draft a first ontology from a database

## Goal

`scowl draft` writes a first ontology and its links to the tables, for a person to correct.

## Context

ScOWLy asked for four commands, and Stewart approved all of them on 2026-12-31: `explain`, `draft`, `test` and `coverage`. Writing these files by hand is the largest barrier to starting. The W3C's Direct Mapping says how tables become classes.

## Acceptance criteria

- [x] `scowl draft` writes Turtle to standard output: a class for each table, a property for each column, and a property for each foreign key. It changes no file and no database.
- [x] `scowl check` finds every column of a draft in its database, and `scowl ask` answers a question with it. A test does both.
- [x] A table without a primary key is left out, with a warning that names it.
- [x] Names with spaces, quotes and letters outside ASCII give files that ScOWL reads.
- [x] The draft says at its top that a person has to check it.
- [x] `scowl-mcp` has it as a read-only tool.
- [x] The README describes the command, with an example that was run.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 8427e7d0 f59805a1 45fe91a8 5c549502 661f67b0 17cb38cb 80c911de.
- 2026-12-30: Doing -> Done. scowl draft writes an ontology with its links from the tables and keys of a database. On all eight databases, check found every column of a draft and ask answered with it.
