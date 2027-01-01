---
id: BL-056
title: Add CEIL, FLOOR, REPLACE and the XSD conversions
priority: Normal
assignee: Claude
depends-on: []
touches: [Query, Databases/Sql]
created: 2027-01-01
completed:
---
# BL-056: Add CEIL, FLOOR, REPLACE and the XSD conversions

## Goal

`CEIL`, `FLOOR`, `REPLACE` and the conversions to XSD types are answered.

## Context

Gap GF-0006, the functions that it calls most useful but `NOW`.

## Acceptance criteria

- [ ] Tests answer each on SQLite, and the contract tests on every database, or it is refused by name there.
- [ ] `RandomQuestionTests` asks the numeric ones.
- [ ] The README says what now works.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: c1b10c40 6d879695 bb1bf696.
