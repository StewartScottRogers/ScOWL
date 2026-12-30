---
id: BL-021
title: Read Firebird
priority: Normal
assignee: Claude
depends-on: []
touches: [Databases/Firebird, Databases/Sql, Databases/Odbc, .github/workflows/check.yml]
created: 2026-12-29
completed:
---
# BL-021: Read Firebird

## Goal

ScOWL answers questions from Firebird 5, as it does from SQL Server, PostgreSQL and SQLite.

## Context

Stewart asked for it on 2026-12-29. It replaces part of [issue 6](https://github.com/StewartScottRogers/ScOWL/issues/6), and ScOWLy waits for it to write its recipe. A provider implements `IDatabaseProvider`, writes its SQL with a `SqlDialect`, and gets one line in `DatabaseCatalogue`. No production project uses a NuGet package so far; keep it that way. [ScOWL-Nest](https://github.com/StewartScottRogers/ScOWL-Nest) starts a loaded test database with `scowl-nest up firebird/chinook`. Its SQL differs more than the others': it pages with `OFFSET ... ROWS FETCH`, keeps unquoted names in capitals, and needs `FROM RDB$DATABASE` for a `SELECT` without a table.

## Acceptance criteria

- [ ] `scowl check` and `scowl ask` work with `--database firebird`.
- [ ] A test class for Firebird 5 derives from `ProviderContractTests` and one from `RandomQuestionContractTests`, and both pass against a real database.
- [ ] The check on GitHub runs those tests on Linux against a real Firebird 5, and fails when they are skipped.
- [ ] ScOWL can only read through its connection: a test shows that the database, or ScOWL before it, refuses a change.
- [ ] The README names `firebird`, what `--connection` takes for it, and what somebody has to install.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 62063f11 544828b1 958429d6 8ba1e313 1c5cbfaf.
