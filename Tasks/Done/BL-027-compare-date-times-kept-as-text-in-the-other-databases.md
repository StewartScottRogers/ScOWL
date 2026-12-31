---
id: BL-027
title: Compare date-times kept as text in the other databases
priority: High
assignee: Claude
depends-on: [BL-026]
touches: [Databases]
created: 2026-12-30
completed: 2026-12-30
---
# BL-027: Compare date-times kept as text in the other databases

## Goal

SQL Server, PostgreSQL, MySQL, MariaDB, Oracle, Firebird and DuckDB compare a text column that the ontology calls an `xsd:dateTime` as a moment, as SQLite does after BL-026.

## Context

Found while fixing BL-026. On SQL Server, 0.4.0-preview.2 gives the same wrong rows from a `varchar` column as SQLite did from a `TEXT` column. The dialects of the other databases also look only at the type of the column, and were not tried. After BL-026, a `ComparedSide` says whether a moment is meant.

## Acceptance criteria

- [x] A test in `ProviderContractTests` compares a text column with an `xsd:dateTime`, for `=`, `<` and `>=`, with a space and with a `T` in the stored text. It passes on all eight databases.
- [x] A text that is no date-time is in no answer of such a comparison on any database, or ScOWL stops with an error that names the reason.
- [x] The README says how a text that holds a date-time is compared.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 21e44586 7f2ba9c7 48c32614.
- 2026-12-30: Doing -> Done. All eight databases compare a text that the ontology calls a date-time as a moment, checked by one shared contract test.
