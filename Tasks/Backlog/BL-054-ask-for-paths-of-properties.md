---
id: BL-054
title: Ask for paths of properties
priority: High
assignee: Claude
depends-on: []
touches: [Query]
created: 2027-01-01
completed:
---
# BL-054: Ask for paths of properties

## Goal

A question can follow paths of properties.

## Context

Gap GF-0002. `/`, `^` and `|` rewrite to what works already. `+` and `*` need recursion in the SQL of each database and may become a task of their own.

## Acceptance criteria

- [ ] Tests answer `/`, `^` and `|`.
- [ ] `+`, `*`, `?` and `!` are refused with a message that says that this path is not supported.
- [ ] The README says what now works.

## Notes

## Log

- 2027-01-01: Created.
