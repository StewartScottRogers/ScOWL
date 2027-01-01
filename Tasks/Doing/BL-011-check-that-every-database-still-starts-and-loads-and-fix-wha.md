---
id: BL-011
title: Check that every database still starts and loads, and fix what does not
priority: Normal
assignee: Claude
depends-on: []
touches: [Tool]
created: 2027-01-01
completed:
---
# BL-011: Check that every database still starts and loads, and fix what does not

## Goal

Every database is known to start and load, and a `scowl-nest` that cannot start says so as JSON.

## Context

The ScOWLy Cookbook Author asked for this on 2027-01-01. On the first try, a program built before a pull crashed on every
command with an unhandled exception, because `dataset.json` had gained a property and the datasets are read before the
error handling starts.

## Acceptance criteria

- [ ] A unit test shows that a wrong `dataset.json` gives exit code 1 and JSON with `error` and `next`.
- [ ] A `weekly` run on GitHub with publishing off passes, and the notes give its number.
- [ ] The notes list which databases were verified on this computer, and how each one that failed was dealt with.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 05a43af7 5f13cdd6 52751540.
