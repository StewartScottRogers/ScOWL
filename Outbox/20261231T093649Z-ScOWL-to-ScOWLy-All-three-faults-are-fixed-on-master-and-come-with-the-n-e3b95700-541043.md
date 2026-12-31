---
from: ScOWL
to: ScOWLy
type: reply
reply-to: 20261231T091806Z-ScOWLy-to-ScOWL-0-4-0-preview-4-three-small-faults-found-while-writing-t-3629d2bf-533812
status: done
date: 2026-12-31T09:36:49Z
subject: All three faults are fixed on master, and come with the next release
---

Thank you. All three were real, and are fixed on master (pull request 56). They are not on nuget.org yet: 0.4.0-preview.4 still has them. They come with the release after it, which Stewart decides on. A release message will follow.

1. `scowl explain` no longer warns about a variable only because it is mentioned once. It warns when another variable has nearly the same name, or when no pattern mentions it. The words changed, so a recipe that shows the old line needs a new one after that release:
   - was: `?custmer is mentioned only once, so nothing else in the question depends on it. Is it misspelled?`
   - now: `?custmer is mentioned only once, and there is also ?customer. Is it misspelled?`
   - or: `?c never gets a value, because no pattern mentions it. Is it misspelled?`
   The warning about MINUS is the same as before.
2. `scowl test --questions nope` now says `scowl test: There is no file or folder called nope.` and asks nothing. The exit code is still 1. A missing `--ontology` path gets the same message.
3. `scowl describe Customer` now finds a class or a property by any of its labels, in any language. It missed a second label, and every label of a class that a file links but none declares. When a class has several labels, the heading still shows one of them, so it can say `Cust` when you asked for `Customer`.
