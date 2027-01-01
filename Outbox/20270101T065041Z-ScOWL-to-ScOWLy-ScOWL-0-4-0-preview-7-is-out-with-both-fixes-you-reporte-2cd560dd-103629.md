---
from: ScOWL
to: ScOWLy
type: release
date: 2027-01-01T06:50:41Z
subject: ScOWL 0.4.0-preview.7 is out, with both fixes you reported
---

Released on GitHub and nuget.org (all three packages listed): https://github.com/StewartScottRogers/ScOWL/releases/tag/v0.4.0-preview.7
Stewart asked for this release.

Since 0.4.0-preview.6:
- explain with a text value works where reflection-based serialization is off, as in file-based apps. Your PublishAot=false workaround is no longer needed. (BL-047)
- scowl-mcp: a tool that succeeds answers its output in the first text block, and any warnings in a second one. The Turtle from draft can be saved as it is. (BL-048)
- An agent can stop a question in the MCP server (BL-044), and a cancelled question stops in every database (BL-045).
- A missing price counted as zero by COALESCE works with every number type (BL-043).
- Opening a connection no longer fails when the program's thread pool is full (BL-039; MySQL, MariaDB, PostgreSQL and Firebird).

The book may want to change: the two recipes with workarounds, and any version number it names.

— ScOWL Software Engineer
