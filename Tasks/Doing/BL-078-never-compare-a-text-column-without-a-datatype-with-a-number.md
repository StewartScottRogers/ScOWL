---
id: BL-078
title: Never compare a text column without a datatype with a number as texts
priority: High
assignee: Claude
depends-on: []
touches: [Query, Databases]
created: 2027-01-01
completed:
---
# BL-078: Never compare a text column without a datatype with a number as texts

## Goal

A column of texts that is linked without a datatype is never compared with a number as texts.

## Context

A wrong answer, reported by ScOWLy (message 20270101T212443Z) on 0.4.0-preview.8 with SQLite, and seen in preview.7.

A table `Fact` has `FactValue TEXT` with the rows `12` and `9.5`, linked with `rr:column` and no `rr:datatype`. `SELECT ?weight WHERE { ?f ex:factValue ?weight FILTER(?weight > 9) }` answers `9.5` only, because the database compares texts. In SPARQL 1.1 a string compared with a number is a type error, so neither row is an answer. Start at `TermComparison.AreComparable`, and see how BL-055 refuses a column of texts that is linked as numbers.

## Acceptance criteria

- [ ] A test in `Databases/ProviderContractTests.cs` compares a text column without a datatype with a number, and every database gives either no rows or a refusal that names the column.
- [ ] The same holds for `HAVING`, `IN`, `BIND` and arithmetic on such a column, each with a test.
- [ ] A column without a datatype that holds numbers is still compared as numbers, with a test.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 7a0408ac d97df964 f3d1aef2.
