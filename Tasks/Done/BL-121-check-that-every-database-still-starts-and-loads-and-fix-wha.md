---
id: BL-121
title: Check that every database still starts and loads, and fix what does not
priority: Normal
assignee: Claude
depends-on: []
touches: [Nest/Tool]
created: 2027-01-01
completed: 2027-01-01
---
# BL-121: Check that every database still starts and loads, and fix what does not

## Goal

Every database is known to start and load, and a `scowl-nest` that cannot start says so as JSON.

## Context

The ScOWLy Cookbook Author asked for this on 2027-01-01. On the first try, a program built before a pull crashed on every
command with an unhandled exception, because `dataset.json` had gained a property and the datasets are read before the
error handling starts.

## Acceptance criteria

- [x] A unit test shows that a wrong `dataset.json` gives exit code 1 and JSON with `error` and `next`.
- [x] A `weekly` run on GitHub with publishing off passes, and the notes give its number.
- [x] The notes list which databases were verified on this computer, and how each one that failed was dealt with.

## Notes

- GitHub: `weekly` run 53108887290 on `master` (1f7d642), publishing off: 137 jobs passed and none failed. Publishing
  off also skips `merge` and `pull`, so pulling the public images was not checked.
- This computer, 14 verified and none failed: `gaps` in all eight engines; `names` in `sqlite`, `duckdb`, `postgres`,
  `mariadb` and `mysql`; and `sqlserver/adventureworks`.
- The rest were not checked here: the run stopped below 20 GB of free disk.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 05a43af7 5f13cdd6 52751540.
- 2027-01-01: Doing -> Done. Every database passed the weekly run, and a checkout that cannot be read is an error in JSON
