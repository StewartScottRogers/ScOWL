---
id: BL-020
title: Read DuckDB
priority: Normal
assignee: Claude
depends-on: []
touches: [Databases/DuckDb, Databases/Sql, .github/workflows/check.yml]
created: 2026-12-29
completed: 2026-12-30
---
# BL-020: Read DuckDB

## Goal

ScOWL answers questions from DuckDB, as it does from SQL Server, PostgreSQL and SQLite.

## Context

Stewart asked for it on 2026-12-29. It replaces part of [issue 6](https://github.com/StewartScottRogers/ScOWL/issues/6), and ScOWLy waits for it to write its recipe. A provider implements `IDatabaseProvider`, writes its SQL with a `SqlDialect`, and gets one line in `DatabaseCatalogue`. No production project uses a NuGet package so far; keep it that way. [ScOWL-Nest](https://github.com/StewartScottRogers/ScOWL-Nest) starts a loaded test database with `scowl-nest up duckdb/chinook`. DuckDB is a file, as SQLite is, and needs no server. SQLite's provider, which calls the native library, is the closest example.

## Acceptance criteria

- [x] `scowl check` and `scowl ask` work with `--database duckdb`.
- [x] A test class for DuckDB derives from `ProviderContractTests` and one from `RandomQuestionContractTests`, and both pass against a real database.
- [x] The check on GitHub runs those tests on Linux against a real DuckDB, and fails when they are skipped.
- [x] ScOWL can only read through its connection: a test shows that the database, or ScOWL before it, refuses a change.
- [x] `--connection` takes the path of the file, and a missing file is an error that creates nothing, with a test.
- [x] The README names `duckdb`, what `--connection` takes for it, and what somebody has to install.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: d28b4f35 c72822cc 7455c839 8ba1e313 b9e577c3 25f625ea.
- 2026-12-30: Doing -> Done. ScOWL answers questions from a DuckDB file with --database duckdb, through DuckDB's own library, read-only and without access to any other file. All 85 tests pass on DuckDB 1.5.6 and 2.0.1 on Windows, and on 2.0.1 in GitHub's checks on Linux, Windows and macOS.
