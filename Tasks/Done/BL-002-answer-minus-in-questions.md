---
id: BL-002
title: Answer MINUS in questions
priority: Normal
assignee: Claude
depends-on: []
touches: [Query]
created: 2026-12-28
completed: 2026-12-29
---
# BL-002: Answer MINUS in questions

## Goal

A question can leave out answers with SPARQL's `MINUS`.

## Context

ScOWL refuses `MINUS` today. `FILTER NOT EXISTS` works and is close, but `MINUS` leaves nothing out when the two sides share no variable. Start at `Query/ScOWL.Query.UnitLibrary/SparqlParser.cs` and `QuestionPlanner.cs`.

## Acceptance criteria

- [x] `StandardAnswers.cs` evaluates `MINUS` as the SPARQL 1.1 standard defines it, and the random questions contain it on all three databases.
- [x] A planner test shows that `MINUS` with no shared variable leaves nothing out.
- [x] The README lists `MINUS` as working.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 68ca58ff 8048c09e 360b01c1.
- 2026-12-29: Doing -> Done. MINUS works as section 18.5 of SPARQL 1.1 says, checked by random questions on SQL Server, PostgreSQL and SQLite. Inside NOT EXISTS it is refused when it uses a variable from outside.
