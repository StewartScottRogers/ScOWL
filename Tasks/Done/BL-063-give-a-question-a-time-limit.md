---
id: BL-063
title: Give a question a time limit
priority: High
assignee: Claude
depends-on: []
touches: [Hosts, CommandLine, Databases]
created: 2027-01-01
completed: 2027-01-01
---
# BL-063: Give a question a time limit

## Goal

A question can be given a time limit, after which it is stopped in the database.

## Context

Gap GF-0013.

## Acceptance criteria

- [x] `ask`, `test` and `scowl-mcp` take a time limit, with tests that show the message.
- [x] The README says how it is given.

## Notes

- `--timeout <seconds>`. There is no limit unless one is given. The .NET API already takes a cancellation token.
- The limit covers connecting and reading every answer, not reading the ontology files.
- What a database that no longer answers can still take is BL-071.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 260fd07e 59075cf2.
- 2027-01-01: Doing -> Done. ask, test and scowl-mcp take --timeout, tests show the message, and the README says how.
