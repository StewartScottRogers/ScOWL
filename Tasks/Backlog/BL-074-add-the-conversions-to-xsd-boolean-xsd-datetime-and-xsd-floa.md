---
id: BL-074
title: Add the conversions to xsd:boolean, xsd:dateTime and xsd:float
priority: Low
assignee: Claude
depends-on: []
touches: [Query, Databases]
created: 2027-01-01
completed:
---
# BL-074: Add the conversions to xsd:boolean, xsd:dateTime and xsd:float

## Goal

`xsd:boolean`, `xsd:dateTime` and `xsd:float` are answered where every database gives the standard's answer, and refused by name elsewhere.

## Context

SPARQL 1.1 section 17.5 has them. BL-056 left them refused as unknown functions. Start with `Query/ScOWL.Query.UnitLibrary/Conversions.cs`. A column's declared datatype does not prove what it holds, so a value from the database that cannot be converted must give no value.

## Acceptance criteria

- [ ] Tests answer each on SQLite, and the contract tests on every database, or it is refused by name there.
- [ ] A value that cannot be converted gives no value, and a test shows it for each.
- [ ] The README says what now works.

## Notes

## Log

- 2027-01-01: Created.
