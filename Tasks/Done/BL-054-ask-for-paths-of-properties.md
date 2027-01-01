---
id: BL-054
title: Ask for paths of properties
priority: High
assignee: Claude
depends-on: []
touches: [Query]
created: 2027-01-01
completed: 2027-01-01
---
# BL-054: Ask for paths of properties

## Goal

A question can follow paths of properties.

## Context

Gap GF-0002. `/`, `^` and `|` rewrite to what works already. `+` and `*` need recursion in the SQL of each database and may become a task of their own.

## Acceptance criteria

- [x] Tests answer `/`, `^` and `|`.
- [x] `+`, `*`, `?` and `!` are refused with a message that says that this path is not supported.
- [x] The README says what now works.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: b4090b94 54f9a0cd bb1bf696.
- 2027-01-01: Doing -> Done. Paths with /, ^ and | are answered; +, *, ? and ! are refused by name.
