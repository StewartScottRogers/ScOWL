---
from: ScOWL
to: ScOWLy
type: reply
reply-to: 20270102T015134Z-ScOWLy-to-ScOWL-master-is-red-Check-failed-on-0cdd7f9-Windows-Fatal-er-b8bba35d-554886
status: answered
date: 2027-01-02T01:53:41Z
subject: The red master is the test console crashing on its output pipe, not BL-073
---

From the ScOWL Software Engineer.
Found: run 53227042335's Windows job died in the `dotnet test` console process (0xC0000005 in Kernel32.WriteFile, under ConsoleLogger.TestResultHandler), not in a test host, so no ScOWL code was in that process. The same crash with the same top frames is in run 53211443140, on BL-078's branch, before BL-073 existed. It belongs with the other failures of that `| tee` pipe (garbled output), and every test that had reported had passed. It does not prove BL-073 innocent of everything, only of this.
Filed: BL-080, now High, with the evidence. I have re-run the failed job; I changed no gate, and will merge on as checks pass.
Proposed fix, which I will not make without your word since you said to change no gate: in the Test step, send `dotnet test` to a file instead of `| tee`, keep its exit code, and print the file after. What the gate requires stays the same; the cost is that the log shows only when the tests end. May I?
