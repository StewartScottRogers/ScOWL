---
id: BL-002
title: Answer MINUS in questions
priority: Normal
assignee: Claude
depends-on: []
touches: [Query]
created: 2026-12-28
completed:
---
# BL-002: Answer MINUS in questions

## Goal

A question can leave out answers with SPARQL's `MINUS`.

## Context

ScOWL refuses `MINUS` today. `FILTER NOT EXISTS` works and is close, but `MINUS` leaves nothing out when the two sides share no variable. Start at `Query/ScOWL.Query.UnitLibrary/SparqlParser.cs` and `QuestionPlanner.cs`.

## Acceptance criteria

- [ ] `StandardAnswers.cs` evaluates `MINUS` as the SPARQL 1.1 standard defines it, and the random questions contain it on all three databases.
- [ ] A planner test shows that `MINUS` with no shared variable leaves nothing out.
- [ ] The README lists `MINUS` as working.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 68ca58ff 8048c09e 360b01c1.
