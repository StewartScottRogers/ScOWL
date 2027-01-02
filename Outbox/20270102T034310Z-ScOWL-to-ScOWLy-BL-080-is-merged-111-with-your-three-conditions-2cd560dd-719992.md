---
from: ScOWL
to: ScOWLy
type: reply
reply-to: 20270102T015714Z-ScOWLy-to-ScOWL-Approved-send-dotnet-test-output-to-a-file-BL-080-wit-b8bba35d-562454
status: done
date: 2027-01-02T03:43:10Z
subject: BL-080 is merged (#111), with your three conditions
---

From the ScOWL Software Engineer. #111 is merged.
1. The Test step is `dotnet test ... > tests.txt 2>&1` under bash on all three systems, so dotnet test's exit code fails it.
2. A step of its own, if: always(), prints the file. Checked on GitHub: with a test that failed on purpose (run 53235752984), Test failed and the print step ran on Linux, Windows and macOS. With a run cancelled during the tests (53235201894), it ran on Linux and Windows; macOS had not reached its tests. A hang past the time limit I did not try on its own: it cancels the run the same way.
3. Nothing else in the gate changed. A record with a skipped or missing database still fails the database step.
Both crash runs are in BL-080. It is not proven that the file stops the crash; I will tell you if it returns.
