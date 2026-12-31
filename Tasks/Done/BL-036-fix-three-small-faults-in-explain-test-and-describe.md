---
id: BL-036
title: Fix three small faults in explain, test and describe
priority: Normal
assignee: Claude
depends-on: []
touches: [CommandLine, Query, Ontology]
created: 2026-12-31
completed: 2026-12-31
---
# BL-036: Fix three small faults in explain, test and describe

## Goal

`explain`, `test` and `describe` no longer say something wrong or misleading in the three cases that ScOWLy reported.

## Context

ScOWLy found them in 0.4.0-preview.4 while writing its recipes (2026-12-31). `QuestionReview.cs` has the warnings of `explain`, `DiskFileSource.cs` finds the files, and `DescribeCommand.cs` looks for names.

## Acceptance criteria

- [x] `scowl explain` gives no warning for `SELECT ?name { ?store ex:name ?name }`. It still warns about `?custmer` beside `?customer`, and about a variable that only a filter mentions.
- [x] `scowl test --questions nope` says that there is no such file or folder, and asks nothing. The exit code is 1.
- [x] `scowl describe Customer` finds a class by any of its labels, also when it has two, and when a file links the class but none declares it.
- [x] A test covers each of them.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: 2efc336d 4ad86571 89d1e509 5ca65b3a.
- 2026-12-31: Doing -> Done. explain warns only about variables that look like another or never get a value, test names a missing folder, and describe finds a class by any of its labels.
