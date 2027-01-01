---
id: BL-050
title: Refuse a question that is too large for SQLite before anything is printed
priority: Normal
assignee: Claude
depends-on: []
touches: [Databases/Sqlite, Databases/Sql, CommandLine/Commands]
created: 2027-01-01
completed:
---
# BL-050: Refuse a question that is too large for SQLite before anything is printed

## Goal

A question that SQLite cannot take is refused in the words of the question, before anything is printed.

## Context

Audit finding AF-0008.

## Acceptance criteria

- [ ] A test with 1,000 conditions in one `FILTER` answers, or gets exit code 1, an empty standard output, and a message from ScOWL that says the question is too large for SQLite.
- [ ] A test with 1,000 values in `IN` and one with 1,000 statements each do the same.
- [ ] A question on a table that does not exist prints nothing on standard output.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 6876524f 52431572 c22491b5.
