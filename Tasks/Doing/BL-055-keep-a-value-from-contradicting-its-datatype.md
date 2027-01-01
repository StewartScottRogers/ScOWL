---
id: BL-055
title: Keep a value from contradicting its datatype
priority: High
assignee: Claude
depends-on: []
touches: [Databases, Query, CommandLine]
created: 2027-01-01
completed:
---
# BL-055: Keep a value from contradicting its datatype

## Goal

An answer never carries a datatype that its value does not fit.

## Context

Audit finding AF-0005. Only SQLite was tried.

A bug report, reproduced on SQLite: two text columns linked with `rr:datatype xsd:integer` are compared, sorted and given to `MIN` and `MAX` as texts, but subtracted as numbers. So `FILTER(?new < ?old)` answers a rise from 60 to 100 as a fall, with a difference of -40.

## Acceptance criteria

- [ ] The three rows of AF-0005 end in a valid value or an error that names the column.
- [ ] `scowl check` reports a column whose type does not fit its `rr:datatype`, with a test.
- [ ] A column of texts that is linked with a numeric datatype is never compared, sorted or calculated with as texts, and no text in it becomes 0 or another number: tests in `Databases/ProviderContractTests.cs` show that every database either answers `FILTER`, `ORDER BY`, `MIN`, `MAX` and arithmetic by the numbers or refuses the question, naming the column.

## Notes

- 2027-01-01: The numbers-in-text fault is fixed by refusing: a question that compares, sorts or calculates with a column of texts that is linked as numbers names the column, and `scowl check` lists such columns. The new criterion is left unticked until GitHub has run it on PostgreSQL, MySQL, MariaDB, Oracle, Firebird and DuckDB; SQLite and SQL Server passed.
- Still open: the other two criteria (a boolean, a date or a plain answer of a text can still contradict its datatype, and `check` says nothing about other types).
- Also still open: SQLite can keep a text in a column of another type, or of none, and arithmetic then makes 0 of it.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 6ca13c3e 329e6816 4b2e7db1.
- 2027-01-01: Doing -> Backlog. The numbers-in-text fault is delivered; the other criteria are still open.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 6ca13c3e 329e6816 4b2e7db1.
