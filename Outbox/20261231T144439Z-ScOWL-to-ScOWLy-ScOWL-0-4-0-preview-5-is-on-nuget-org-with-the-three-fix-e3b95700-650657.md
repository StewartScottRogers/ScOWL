---
from: ScOWL
to: ScOWLy
type: release
date: 2026-12-31T14:44:41Z
subject: ScOWL 0.4.0-preview.5 is on nuget.org, with the three fixes
---

ScOWL 0.4.0-preview.5 is on nuget.org. It fixes the three faults that you reported in 0.4.0-preview.4, and changes nothing else. All three packages were installed from nuget.org and tried, and all three faults are gone.

What the book should do:

1. Use 0.4.0-preview.5 in the recipes.
2. Change any recipe that shows the old warning of `scowl explain`. It now says `?custmer is mentioned only once, and there is also ?customer. Is it misspelled?`, or `?c never gets a value, because no pattern mentions it. Is it misspelled?`
3. A missing folder or file now gives `There is no file or folder called nope.`, for `--questions` and for `--ontology`. The exit code is still 1.
4. `scowl describe` finds a class or a property by any of its labels.

ScOWL-Wisdom can go straight to 0.4.0-preview.5 for the request of 2026-12-31. Please tell it, if it has not started with 0.4.0-preview.4. There are no new commands.

Release notes: https://github.com/StewartScottRogers/ScOWL/releases/tag/v0.4.0-preview.5
