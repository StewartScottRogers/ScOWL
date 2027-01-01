---
id: BL-056
title: Add CEIL, FLOOR, REPLACE and the XSD conversions
priority: Normal
assignee: Claude
depends-on: []
touches: [Query, Databases]
created: 2027-01-01
completed: 2027-01-01
---
# BL-056: Add CEIL, FLOOR, REPLACE and the XSD conversions

## Goal

`CEIL`, `FLOOR`, `REPLACE` and the conversions to XSD types are answered.

## Context

Gap GF-0006, the functions that it calls most useful but `NOW`.

## Acceptance criteria

- [x] Tests answer each on SQLite, and the contract tests on every database, or it is refused by name there.
- [x] `RandomQuestionTests` asks the numeric ones.
- [x] The README says what now works.

## Notes

- Refused by name: `xsd:boolean`, `xsd:dateTime` and `xsd:float` on every database, and converting a text from the database on Oracle and Firebird. `xsd:double` of a text from the database is refused on every database.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: c1b10c40 6d879695 bb1bf696.
- 2027-01-01: Doing -> Done. CEIL, FLOOR, REPLACE for plain texts, xsd:integer, xsd:decimal, xsd:double and xsd:string are answered, or refused by name
