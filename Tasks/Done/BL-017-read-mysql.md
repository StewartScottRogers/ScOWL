---
id: BL-017
title: Read MySQL
priority: Normal
assignee: Claude
depends-on: []
touches: [Databases/MySql, Databases/Sql, .github/workflows/check.yml]
created: 2026-12-29
completed: 2026-12-30
---
# BL-017: Read MySQL

## Goal

ScOWL answers questions from MySQL 8.4, as it does from SQL Server, PostgreSQL and SQLite.

## Context

Stewart asked for it on 2026-12-29. It replaces part of [issue 6](https://github.com/StewartScottRogers/ScOWL/issues/6), and ScOWLy waits for it to write its recipe. A provider implements `IDatabaseProvider`, writes its SQL with a `SqlDialect`, and gets one line in `DatabaseCatalogue`. No production project uses a NuGet package so far; keep it that way. [ScOWL-Nest](https://github.com/StewartScottRogers/ScOWL-Nest) starts a loaded test database with `scowl-nest up mysql/chinook`. PostgreSQL's provider is the closest example: it speaks the server's own protocol, so that nobody has to install a driver. MySQL compares text without regard to capitals or accents, and reads double quotes as a text unless `ANSI_QUOTES` is on.

## Acceptance criteria

- [x] `scowl check` and `scowl ask` work with `--database mysql`.
- [x] A test class for MySQL 8.4 derives from `ProviderContractTests` and one from `RandomQuestionContractTests`, and both pass against a real database.
- [x] The check on GitHub runs those tests on Linux against a real MySQL 8.4, and fails when they are skipped.
- [x] ScOWL can only read through its connection: a test shows that the database, or ScOWL before it, refuses a change.
- [x] The README names `mysql`, what `--connection` takes for it, and what somebody has to install.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: e634172e 0f02386a 19d8e2f3 8ba1e313 93d9f8fc.
- 2026-12-30: Doing -> Done. ScOWL answers questions from MySQL with --database mysql. All 80 of its tests pass on 8.0, 8.4 and 9.7, and on GitHub against 8.4 with none skipped.
