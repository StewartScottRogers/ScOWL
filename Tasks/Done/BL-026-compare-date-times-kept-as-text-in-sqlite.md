---
id: BL-026
title: Compare date-times kept as text in SQLite
priority: High
assignee: Claude
depends-on: []
touches: [Query, Databases/Abstractions, Databases/Sql, Databases/Sqlite, Ontology, CommandLine/Composition]
created: 2026-12-30
completed: 2026-12-30
---
# BL-026: Compare date-times kept as text in SQLite

## Goal

A SQLite column that the ontology calls an `xsd:dateTime` is compared as a moment, whatever type the column was created with.

## Context

ScOWLy reported it for 0.4.0-preview.2 on 2026-12-31. A `TEXT` column with `2026-01-01 00:00:00` is compared with `2026-01-01T00:00:00` as a text, so `FILTER` gives wrong rows without a message. SQLite has no type for times, so a `TEXT` column is usual. `SqliteDialect` looks only at the type of the column. ScOWLy also reported that `scowl status` names three of the eight databases.

## Acceptance criteria

- [x] ScOWLy's question answers `2026-01-01 00:00:00` and `2026-01-31 14:30:00` from a `TEXT` column, a `VARCHAR` column and a column without a type.
- [x] `=`, `!=` and `HAVING(MAX(?at) >= …)` with an `xsd:dateTime` are right on such a column too, and a test covers each.
- [x] A text that is no date-time is in no answer of such a comparison, and causes no error.
- [x] A column without a datatype in the ontology is still compared as a text with a text.
- [x] `scowl status` names every database that ScOWL reads, and a test fails when one is missing.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 676ee85c d1b3bae5 c64c82d2 d229e23a 94b70dd8.
- 2026-12-30: Doing -> Done. SQLite compares a text that the ontology calls a date-time as a moment, and scowl status names all eight databases.
