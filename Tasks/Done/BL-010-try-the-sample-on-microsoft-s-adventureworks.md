---
id: BL-010
title: Try the sample on Microsoft's AdventureWorks
priority: Normal
assignee: Claude
depends-on: []
touches: [Samples]
created: 2026-12-28
completed: 2027-01-01
---
# BL-010: Try the sample on Microsoft's AdventureWorks

## Goal

It is known that the sample works on the real AdventureWorks database.

## Context

The README says that it has only been run on tables of our own with the same names. Stewart must first allow the download of Microsoft's backup file, or point to a server that has the database.

## Acceptance criteria

- [x] `scowl check` finds no missing column on AdventureWorks2022, and the question in the README gives answers.
- [x] The README says that it was tried, and on which version.

## Notes

Stewart allowed ScOWL-Nest's database on 2027-01-01, relayed by the Chief of Staff, so the task is Claude's now.

## Log

- 2026-12-28: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 7b04c8fd 85591e53.
- 2027-01-01: Doing -> Done. check finds all 11 linked columns on AdventureWorks 2022, and the README's question answers.
