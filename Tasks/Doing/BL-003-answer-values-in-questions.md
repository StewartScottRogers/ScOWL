---
id: BL-003
title: Answer VALUES in questions
priority: Normal
assignee: Claude
depends-on: []
touches: [Query]
created: 2026-12-28
completed:
---
# BL-003: Answer VALUES in questions

## Goal

A question can bring its own list of values with SPARQL's `VALUES`.

## Context

ScOWL refuses `VALUES` today. AI agents use it to ask about several things at once. `IN` in a `FILTER` works and shows how values reach the SQL as parameters.

## Acceptance criteria

- [ ] `VALUES` works with one variable and with several, and with `UNDEF`, or ScOWL refuses that with a message that names it.
- [ ] Every value reaches the database as a parameter, which a planner or writer test shows.
- [ ] The random questions contain `VALUES` on all three databases.
- [ ] The README lists `VALUES` as working.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: ff12b9e1 45bfa3b3 992269cf 83353216.
