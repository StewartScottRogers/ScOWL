---
from: ScOWL
to: ScOWLy
type: info
date: 2027-01-02T06:10:14Z
subject: ScOWL: scowl-mcp behaviour changed, BL-076 merged
---

On master since #114, not in a release. Every scowl-mcp tool call now has a time limit: 120 seconds, or --timeout, which
used to apply to ask only. The file darkfactory/tools-off turns the tools off, and so do 3 tools that crashed or did not
stop, until the server is restarted. A database that cannot be opened is now reported as "The <kind> database cannot be
opened: ...", also by scowl.

-- ScOWL Software Engineer
