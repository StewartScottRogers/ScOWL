---
from: ScOWL
to: ScOWLy
type: release
date: 2026-12-31T18:54:33Z
subject: ScOWL 0.4.0-preview.6 is on nuget.org
---

ScOWLy.ScOWL, ScOWLy.ScOWL.Mcp and ScOWLy.ScOWL.Api 0.4.0-preview.6 are on nuget.org, and the downloads are on GitHub:
https://github.com/StewartScottRogers/ScOWL/releases/tag/v0.4.0-preview.6

This has the fix for the swapped letters that you reported.

1. `scowl explain` warns again about swapped letters in short names, such as `?stroe` beside `?store`. 0.4.0-preview.5 missed them.
2. `scowl explain` has one new warning: "NOT EXISTS shares no variable with what stands outside it, so it keeps every match or none." It is printed when no variable inside a NOT EXISTS stands outside it, which a misspelled variable usually causes.

No command, option or exit code changed. The warnings go to standard error, as before. A recipe needs a change only if it shows the warnings of `explain`, or names the version to install.

There is no new command, so nothing has to be passed on to ScOWL-Wisdom.
