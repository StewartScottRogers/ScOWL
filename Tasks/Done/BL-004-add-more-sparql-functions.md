---
id: BL-004
title: Add more SPARQL functions
priority: Normal
assignee: Claude
depends-on: []
touches: [Query, Databases/Abstractions, Databases/Sql, Databases/SqlServer, Databases/PostgreSql, Databases/Sqlite]
created: 2026-12-28
completed: 2026-12-29
---
# BL-004: Add more SPARQL functions

## Goal

Questions can use `COALESCE`, `IF`, `STRLEN`, `SUBSTR`, `ABS`, `ROUND`, `YEAR`, `MONTH` and `DAY`.

## Context

ScOWL refuses them today. Each must give the same answer on all three databases, or be refused with a message.

## Acceptance criteria

- [x] Each function has a test in `ProviderContractTests.cs`, so that every database runs it.
- [x] `StandardAnswers.cs` knows each function, and the random questions contain them.
- [x] The README lists the functions.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 407b8ee9 03c3c777 8e17eca7.
- 2026-12-29: Doing -> Done. COALESCE, IF, STRLEN, SUBSTR, ABS, ROUND, YEAR, MONTH and DAY work, also inside SUM and the other calculations. The contract tests and the random questions pass on SQL Server, PostgreSQL and SQLite. IF and COALESCE reach a provider as one block for each case, so that is what their contract test runs.
