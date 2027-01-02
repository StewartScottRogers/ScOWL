---
id: BL-130
title: scowl-mcp stops a late tool even when the computer is too busy for a timer
priority: High
assignee: Claude
depends-on: []
touches: [Hosts/Mcp]
created: 2027-01-02
completed:
---
# BL-130: scowl-mcp stops a late tool even when the computer is too busy for a timer

## Goal

`scowl-mcp` says that a late tool took too long also when every thread of .NET's pool is busy.

## Context

`Run_QuestionThatTakesTooLong_IsStoppedAndSaysSo` failed on Windows on `master` (run 53266440643): after 15 s the answer was the database's own error, not that the time limit of 1 s was over. The limit was a timer, which waits for a free thread of the pool. ScOWLy asked for the cause to be fixed, with no limit raised and no test dropped.

## Acceptance criteria

- [ ] A test with every pool thread busy gets the answer that the tool took too long, and fails without the fix.
- [ ] No time limit in a test is raised and no test is removed.

## Notes

## Log

- 2027-01-02: Created.
- 2027-01-02: Backlog -> Doing. Claimed; ScOWLy asked for it. Criteria at claim: a8d9359a e33bba4a.
