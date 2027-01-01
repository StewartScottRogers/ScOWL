---
id: BL-059
title: Stop a cancelled question when the server cannot be told to stop
priority: Normal
assignee: Claude
depends-on: []
touches: [Databases]
created: 2027-01-01
completed: 2027-01-01
---
# BL-059: Stop a cancelled question when the server cannot be told to stop

## Goal

A cancelled question stops, or ScOWL says that it could not stop it, and the next call is not held up.

## Context

Audit finding AF-0011.

## Acceptance criteria

- [x] A test shows that a waiting receive ends at once on cancellation when the second sign-in fails, on Windows too.
- [x] The README says truly when a question may go on in the database.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 2ff26de5 c5454d8c.
- 2027-01-01: Doing -> Done. A cancelled question no longer holds ScOWL up when the server cannot be told to stop. That it may go on in the database is said in the README, not at run time.
