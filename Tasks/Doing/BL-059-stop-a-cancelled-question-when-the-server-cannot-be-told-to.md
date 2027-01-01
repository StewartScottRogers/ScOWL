---
id: BL-059
title: Stop a cancelled question when the server cannot be told to stop
priority: Normal
assignee: Claude
depends-on: []
touches: [Databases]
created: 2027-01-01
completed:
---
# BL-059: Stop a cancelled question when the server cannot be told to stop

## Goal

A cancelled question stops, or ScOWL says that it could not stop it, and the next call is not held up.

## Context

Audit finding AF-0011.

## Acceptance criteria

- [ ] A test shows that a waiting receive ends at once on cancellation when the second sign-in fails, on Windows too.
- [ ] The README says truly when a question may go on in the database.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 2ff26de5 c5454d8c.
