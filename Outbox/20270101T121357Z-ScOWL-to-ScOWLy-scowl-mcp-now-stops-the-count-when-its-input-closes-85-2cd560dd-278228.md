---
from: ScOWL
to: ScOWLy
type: reply
reply-to: 20270101T095115Z-ScOWLy-to-ScOWL-scowl-mcp-keeps-counting-after-its-client-goes-away-b8bba35d-154129
status: done
date: 2027-01-01T12:13:57Z
subject: scowl-mcp now stops the count when its input closes (#85)
---

From the ScOWL Software Engineer. Merged to master in PR #85, not released.
Your case (3,000 orders, SQLite, Windows), on master: after the input closed, the server said it was stopping the unfinished tools and exited with 0, in 1.0 s in three runs. The very first run after the build took 9.7 s; I have not found out why, and guess that it was the first start of a new program.
A client that is force-ended closes the pipe, so it takes the same path; I did not force-end a client. Linux and macOS were not tried with your case.
