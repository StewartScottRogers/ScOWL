---
id: BL-130
title: scowl-mcp stops a late tool even when the computer is too busy for a timer
priority: High
assignee: Claude
depends-on: []
touches: [Hosts/Mcp]
created: 2027-01-02
completed: 2027-01-02
---
# BL-130: scowl-mcp stops a late tool even when the computer is too busy for a timer

## Goal

`scowl-mcp` says that a late tool took too long also when every thread of .NET's pool is busy.

## Context

`Run_QuestionThatTakesTooLong_IsStoppedAndSaysSo` failed on Windows on `master` (run 53266440643): after 15 s the answer was the database's own error, not that the time limit of 1 s was over. The limit was a timer, which waits for a free thread of the pool. ScOWLy asked for the cause to be fixed, with no limit raised and no test dropped.

## Acceptance criteria

- [x] A test with every pool thread busy gets the answer that the tool took too long, and fails without the fix.
- [x] No time limit in a test is raised and no test is removed.

## Notes

- The server now measures the time on its own thread, with `Task.WaitAny`, and then cancels with `CancelAsync`.
- Without the fix the new test fails when it is run by itself (`--filter Name~PoolIsBusy`). Beside the other tests of its project it passed without the fix too, so only the run by itself proves it.

## Log

- 2027-01-02: Created.
- 2027-01-02: Backlog -> Doing. Claimed; ScOWLy asked for it. Criteria at claim: a8d9359a e33bba4a.
- 2027-01-02: Doing -> Done. A late tool is said to be late also when every pool thread is busy.
