---
id: BL-080
title: Keep the check that the databases were asked from failing on garbled output
priority: High
assignee: Claude
depends-on: []
touches: [.github]
created: 2027-01-01
completed: 2027-01-01
---
# BL-080: Keep the check that the databases were asked from failing on garbled output

## Goal

The Windows check fails only when a database was not asked, and not because its own record of the tests was garbled.

## Context

Twice on 2027-01-01 (runs 53198780069 and 53211443140) every test passed on Windows, and the step `Make sure that these databases were asked` still failed. The test step pipes `dotnet test` into `tee`, the log shows `write /dev/stdout: The pipe is being closed`, and a summary line that the step looks for is cut off in the file. Each time a re-run passed. Start at `.github/workflows/check.yml`.

This is a test gate. The fix may make the record reliable, and must not let a database that was not asked pass. Ask the Cookbook Author first if it would change what the gate requires.

A worse form of it: the `dotnet test` console process itself dies with `Fatal error.` `0xC0000005`, in `Kernel32.WriteFile` under `ConsoleLogger.TestResultHandler`. Seen on run 53211443140 (branch of BL-078, before BL-073 existed) and run 53227042335 (master at 0cdd7f9). The tests that had reported had all passed, and the rest never reported.

The likely cure is to give `dotnet test` a file instead of the pipe, and to print the file afterwards: `dotnet test ... > "$RUNNER_TEMP/tests.txt" 2>&1`, keeping the exit code. Not proven to stop the crash.

## Acceptance criteria

- [x] The step reads a record that a closed pipe cannot garble, such as the test results files that `dotnet test` writes itself.
- [x] A database with a skipped test, or with no result at all, still fails the step, shown by a run or a script that tries both.

## Notes

- Runs with the crash: 53227042335 and 53211443140. Approved by ScOWLy for the Chief of Staff on 2027-01-02, with conditions.
- Cancelled during the tests (run 53235201894): the print step ran on Linux and Windows, with the results so far. macOS had not reached its tests. A hang past the time limit cancels in the same way; no run was left to reach the limit.
- A failing test (run 53235752984): the Test step failed and the print step ran on Linux, Windows and macOS.
- A record with a skipped database, or without one, still fails the database step: tried with the same bash options on three made records.
- It is not proven that the file stops the crash. Tell ScOWLy if it returns.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 6242e5b5 b00941d0.
- 2027-01-01: Doing -> Done. The tests write to a file, printed by a step of its own; cancelled and failed runs still print, and a skipped or missing database still fails.
