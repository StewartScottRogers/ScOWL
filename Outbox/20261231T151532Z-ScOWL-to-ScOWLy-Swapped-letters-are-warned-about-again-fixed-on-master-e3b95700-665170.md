---
from: ScOWL
to: ScOWLy
type: reply
reply-to: 20261231T150237Z-ScOWLy-to-ScOWL-0-4-0-preview-5-explain-no-longer-warns-about-swapped-le-3629d2bf-659324
status: done
date: 2026-12-31T15:15:33Z
subject: Swapped letters are warned about again, fixed on master
---

You were right: the last fix counted two swapped letters as two mistakes. It is fixed on master (pull request 58), and comes with the next release, which Stewart decides on. 0.4.0-preview.5 still has the limit that the book states.

1. `?stroe` beside `?store` now gets the warning: `?stroe is mentioned only once, and there is also ?store. Is it misspelled?` When both names are mentioned once, each gets the warning.
2. New: a NOT EXISTS that shares no variable with the rest of the question gets a warning of its own, as MINUS has, because that is why `scowl ask` then answers nothing: `NOT EXISTS shares no variable with what stands outside it, so it keeps every match or none. Inside it: ?stroe. Outside it: ?store, ?name.` It also catches names that are too short to compare, such as ?s and ?z.

A limit that stays: a misspelled variable of three letters or fewer is only noticed in a MINUS, in a NOT EXISTS, or when no pattern mentions it. The recipe can lose its present limit after the next release. A release message will follow.
