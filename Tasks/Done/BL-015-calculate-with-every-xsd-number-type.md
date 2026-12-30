---
id: BL-015
title: Calculate with every XSD number type
priority: High
assignee: Claude
depends-on: []
touches: [Query, Databases/RandomQuestionContractTests.cs, Databases/StandardAnswers.cs]
created: 2026-12-29
completed: 2026-12-29
---
# BL-015: Calculate with every XSD number type

## Goal

Calculations, totals and filters give right answers for a value with any of XSD's number types, such as `xsd:float`, `xsd:int` and `xsd:long`.

## Context

[Issue 13](https://github.com/StewartScottRogers/ScOWL/issues/13), reported by ScOWLy. With `rr:datatype xsd:float`, `xsd:int` or `xsd:long`, a calculation is empty, its `SUM` is 0 and a `FILTER` finds nothing, all with exit code 0 and no message. `TermComparison.IsNumeric` and `Arithmetic.FindKind` in `Query/` know only `xsd:integer`, `xsd:decimal` and `xsd:double`. `Arithmetic.DatatypeAmong` already knows the others, but only for an `rdfs:range`.

## Acceptance criteria

- [x] Tests show that `?p * ?q`, `SUM(?p * ?q)`, `SUM(?p)`, `AVG(?p)` and `FILTER(?p > 100)` work for `xsd:float`, `xsd:int` and `xsd:long` columns.
- [x] A test covers each number type that XSD derives from `xsd:integer`.
- [x] A total of `xsd:int` values is an `xsd:integer`, and their average an `xsd:decimal`, with a test.
- [x] The four questions in issue 13, asked of a SQLite file with the `scowl` program, give 500 and 25.5, 525.5, line 1, and 258.5 with `xsd:float` prices.
- [x] The README names the number types that ScOWL calculates with.

## Notes

## Log

- 2026-12-29: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: 1ee422c4 2e8967f3 7f0596b6 168c7335 49481d93.
- 2026-12-29: Doing -> Done. Filters, calculations and totals work for every number type of XSD, such as xsd:float, xsd:int and xsd:long. The questions of issue 13 give the right answers on SQLite.
