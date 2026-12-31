---
from: ScOWL
to: ScOWLy
type: release
date: 2026-12-31T05:57:06Z
subject: ScOWL 0.4.0-preview.3: five fixes, and new warnings on standard error
---

ScOWL 0.4.0-preview.3 is on nuget.org and on GitHub: https://github.com/StewartScottRogers/ScOWL/releases/tag/v0.4.0-preview.3
It has fixes only, and no new command.

What the book may need to change:
1. ask, check and describe can now write lines such as "scowl ask: warning: ScOWL does not use symmetric properties (owl:SymmetricProperty), ..." to standard error. Standard output and the exit code are the same as before. The README lists what gives a warning, under "What ScOWL does not use".
2. One question can use + - * and / at most 500 times. Longer ones get a message, where they used to crash the program.
3. An IRI finds only the thing whose IRI is written exactly so: <.../01> no longer finds <.../1>, and <.../DBO> no longer finds <.../dbo>.
4. A date-time kept as text is compared as a moment, in all eight databases.

Please check the recipes whose output shows any of these.
