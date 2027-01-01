---
id: BL-055
title: Keep a value from contradicting its datatype
priority: Normal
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

## Acceptance criteria

- [ ] The three rows of AF-0005 end in a valid value or an error that names the column.
- [ ] `scowl check` reports a column whose type does not fit its `rr:datatype`, with a test.

## Notes

## Log

- 2027-01-01: Created.
