---
id: BL-043
title: Calculate over COALESCE with every number type
priority: High
assignee: Claude
depends-on: []
touches: [Query]
created: 2026-12-31
completed: 2026-12-31
---
# BL-043: Calculate over COALESCE with every number type

## Goal

`SUM(COALESCE(?price, 0))` works for a price of every number type.

## Context

Audit finding AF-0007. The README recommends it, and it fails unless the price is an `xsd:integer`. `QuestionPlanner.cs` explains near "must share a slot with the prices" how a 0 joins the prices. Picked on 2026-12-31, when Stewart asked for waiting work to be done.

## Acceptance criteria

- [x] The question of AF-0007 answers 13.75, and a test shows it for `xsd:decimal`, `xsd:double`, `xsd:float`, `xsd:int` and `xsd:long`.
- [x] The answer has the same datatype as the sum without `COALESCE`.
- [x] No message names a variable that is not in the question, such as `?value 1`.
- [x] AF-0007 is closed.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: e3a7bab4 2e0c3402 48bae8ee 9a5d7932.
- 2026-12-31: Doing -> Backlog. One criterion was imprecise: ScOWL gives every total of xsd:float as xsd:double, with COALESCE and without it.
- 2026-12-31: Backlog -> Doing. Criteria at claim: e3a7bab4 1af33560 48bae8ee 9a5d7932.
- 2026-12-31: Doing -> Done. SUM(COALESCE(?price, 0)) works for a price of every number type. A fixed number takes the datatype of the numbers it is added to.
