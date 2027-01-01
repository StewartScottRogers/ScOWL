---
title: The test "a call cancelled before its turn never starts" passes although it starts
status: accepted
area: tests
severity: Low
tasks: BL-060
---

In a copy, make `FakeCommand` in `McpServerTests.cs` write a line to a file when it gets `wait`. Then run `Run_CallCancelledBeforeItsTurn_NeverStarts`.

- **Happened:** the test passed, and the file held two lines, `started, cancelled=True`, one for id `1` and one for id `"1"`.
- **Expected:** a call cancelled before its turn does not start the command, and the test fails if it does.

The test only sees that no answer comes. That is also true when the command runs and its result is thrown away. AF-0012, case 1, shows the effect.
