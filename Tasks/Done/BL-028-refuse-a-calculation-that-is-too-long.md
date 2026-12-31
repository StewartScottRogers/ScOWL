---
id: BL-028
title: Refuse a calculation that is too long
priority: High
assignee: Claude
depends-on: []
touches: [Query/ScOWL.Query.UnitLibrary/SparqlParser.cs, Query/ScOWL.Query.UnitTests/SparqlParserTests.cs]
created: 2026-12-30
completed: 2026-12-30
---
# BL-028: Refuse a calculation that is too long

## Goal

No question can end ScOWL with a stack overflow.

## Context

Stewart asked for the three serious audit findings to be fixed on 2026-12-31. This is AF-0001. Every `+`, `-`, `*` and `/` puts the calculation before it one level deeper, and about 1,500 levels are too many for the stack.

## Acceptance criteria

- [x] A question with 3,000 additions, and one with 3,000 multiplications, get an error that says how many are allowed, from `scowl` and from `scowl-mcp`, and the server answers the next message.
- [x] A question with 300 additions still gets its answer.
- [x] Questions with 3,000 `UNION`s, statements, `BIND`s, `OPTIONAL`s, conditions, brackets and values were tried, and none ends ScOWL.
- [x] AF-0001 is `accepted` and names this task.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 82e6ccb5 2299a952 adc30a87 925f55ef.
- 2026-12-30: Doing -> Done. A question can calculate at most 500 times, and 22 kinds of huge question were tried: none ends ScOWL any more.
