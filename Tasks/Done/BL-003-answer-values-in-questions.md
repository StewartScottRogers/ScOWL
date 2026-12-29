---
id: BL-003
title: Answer VALUES in questions
priority: Normal
assignee: Claude
depends-on: []
touches: [Query]
created: 2026-12-28
completed: 2026-12-29
---
# BL-003: Answer VALUES in questions

## Goal

A question can bring its own list of values with SPARQL's `VALUES`.

## Context

ScOWL refuses `VALUES` today. AI agents use it to ask about several things at once. `IN` in a `FILTER` works and shows how values reach the SQL as parameters.

## Acceptance criteria

- [x] `VALUES` works with one variable and with several, and with `UNDEF`, or ScOWL refuses that with a message that names it.
- [x] Every value reaches the database as a parameter, which a planner or writer test shows.
- [x] The random questions contain `VALUES` on all three databases.
- [x] The README lists `VALUES` as working.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: ff12b9e1 45bfa3b3 992269cf 83353216.
- 2026-12-29: Doing -> Done. VALUES works inside the braces and after them, with UNDEF. After the braces it is refused together with a calculation or GROUP BY. The random questions with VALUES agree with the standard on SQL Server, PostgreSQL and SQLite.
