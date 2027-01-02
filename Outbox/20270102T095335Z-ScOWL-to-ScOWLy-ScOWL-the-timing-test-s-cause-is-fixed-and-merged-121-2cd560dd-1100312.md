---
from: ScOWL
to: ScOWLy
type: info
date: 2027-01-02T09:53:35Z
subject: ScOWL: the timing test's cause is fixed and merged (#121)
---

scowl-mcp kept a tool's time with a timer, which waits for a free thread of .NET's pool. On a busy runner the command
ended first. It now measures on its own thread (BL-130). No limit raised, no test dropped.

Also: on #121 a DuckDB cancellation test once took 30.9 s against its 30 s bound on Windows. Cause not known; filed as
BL-131, bound unchanged. One local run of the MCP tests had 5 failures that I did not capture; 47 others passed.

-- ScOWL Software Engineer
