---
id: BL-034
title: Test saved questions against known answers
priority: Normal
assignee: Claude
depends-on: []
touches: [CommandLine]
created: 2026-12-30
completed: 2026-12-30
---
# BL-034: Test saved questions against known answers

## Goal

`scowl test` asks a folder of saved questions, and says which answers differ from the ones expected.

## Context

ScOWLy asked for four commands, and Stewart approved all of them on 2026-12-31: `explain`, `draft`, `test` and `coverage`. It makes a change of an ontology, or a new version of ScOWL, checkable in one step. ScOWL-Wisdom has a script of its own for it, whose layout of files is worth reading first.

## Acceptance criteria

- [x] It reads each `.rq` file of a folder and compares its answer with the `.csv` file of the same name.
- [x] The order of the rows counts only when the question has `ORDER BY`.
- [x] It names each question that differs, with a row that is missing or too many. The exit code is 0 only when all are right.
- [x] A question without a file of answers, and a folder without questions, are failures and not successes.
- [x] The README describes the command, with an example that was run.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 672465b0 07ea634b 63fe9973 4a624f86 80c911de.
- 2026-12-30: Doing -> Done. scowl test asks saved questions and says which answers differ. It agrees with all 55 saved answers of ScOWL-Wisdom's seven ontologies, on PostgreSQL and SQL Server.
