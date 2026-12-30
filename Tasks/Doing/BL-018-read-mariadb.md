---
id: BL-018
title: Read MariaDB
priority: Normal
assignee: Claude
depends-on: [BL-017]
touches: [Databases/MySql, Databases/Sql, .github/workflows/check.yml]
created: 2026-12-29
completed:
---
# BL-018: Read MariaDB

## Goal

ScOWL answers questions from MariaDB, as it does from SQL Server, PostgreSQL and SQLite.

## Context

Stewart asked for it on 2026-12-29. It replaces part of [issue 6](https://github.com/StewartScottRogers/ScOWL/issues/6), and ScOWLy waits for it to write its recipe. A provider implements `IDatabaseProvider`, writes its SQL with a `SqlDialect`, and gets one line in `DatabaseCatalogue`. No production project uses a NuGet package so far; keep it that way. [ScOWL-Nest](https://github.com/StewartScottRogers/ScOWL-Nest) starts a loaded test database with `scowl-nest up mariadb/chinook`. MariaDB speaks MySQL's protocol, so this builds on BL-017. What differs is mostly how somebody signs in, some types and some functions.

## Acceptance criteria

- [ ] `scowl check` and `scowl ask` work with `--database mariadb`.
- [ ] A test class for MariaDB derives from `ProviderContractTests` and one from `RandomQuestionContractTests`, and both pass against a real database.
- [ ] The check on GitHub runs those tests on Linux against a real MariaDB, and fails when they are skipped.
- [ ] ScOWL can only read through its connection: a test shows that the database, or ScOWL before it, refuses a change.
- [ ] The README names `mariadb`, what `--connection` takes for it, and what somebody has to install.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: aeef7c2d 3fae805e 64adf7e2 8ba1e313 51c2e50e.
