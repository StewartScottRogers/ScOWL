---
id: BL-019
title: Read Oracle Database
priority: Normal
assignee: Claude
depends-on: []
touches: [Databases/Oracle, Databases/Sql, Databases/Odbc, .github/workflows/check.yml]
created: 2026-12-29
completed: 2026-12-30
---
# BL-019: Read Oracle Database

## Goal

ScOWL answers questions from Oracle Database Free, as it does from SQL Server, PostgreSQL and SQLite.

## Context

Stewart asked for it on 2026-12-29. It replaces part of [issue 6](https://github.com/StewartScottRogers/ScOWL/issues/6), and ScOWLy waits for it to write its recipe. A provider implements `IDatabaseProvider`, writes its SQL with a `SqlDialect`, and gets one line in `DatabaseCatalogue`. No production project uses a NuGet package so far; keep it that way. [ScOWL-Nest](https://github.com/StewartScottRogers/ScOWL-Nest) starts a loaded test database with `scowl-nest up oracle/chinook`. SQL Server's provider, which uses an ODBC driver, is the closest example. Oracle takes an empty text for a missing value, needs `FROM dual` for a `SELECT` without a table, and keeps unquoted names in capitals. ScOWL-Nest has no `gaps` and no `names` for it. Oracle's software has terms of its own: when a driver or an image needs them accepted, that is Stewart's decision, so move the task to `Blocked` and say so.

## Acceptance criteria

- [x] `scowl check` and `scowl ask` work with `--database oracle`.
- [x] A test class for Oracle Database Free derives from `ProviderContractTests` and one from `RandomQuestionContractTests`, and both pass against a real database.
- [x] The check on GitHub runs those tests on Linux against a real Oracle Database Free, and fails when they are skipped.
- [x] ScOWL can only read through its connection: a test shows that the database, or ScOWL before it, refuses a change.
- [x] The README says how ScOWL treats an empty text in Oracle, and a test shows it.
- [x] The README names `oracle`, what `--connection` takes for it, and what somebody has to install.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-30: Backlog -> Blocked. Waits for Stewart to accept Oracle's terms, or not: those of Oracle Database Free, for the tests on Stewart's computer and on GitHub, and those of the Instant Client with its ODBC driver.
- 2026-12-30: Blocked -> Doing. Stewart accepted Oracle's free licence terms on 2026-12-30: for Oracle Database Free in the tests and for the Instant Client with its ODBC driver, on Stewart's computer and in GitHub's checks. Firebird is merged. Criteria at claim: ae2a7a91 a1b38302 57d3ce0b 8ba1e313 f6f30e64 28bcff62.
- 2026-12-30: Doing -> Done. ScOWL reads Oracle Database 23ai and later through Oracle's own ODBC driver. All 96 tests pass against a real Oracle Database Free on Linux, here and on GitHub. Not tried on Windows and macOS.
