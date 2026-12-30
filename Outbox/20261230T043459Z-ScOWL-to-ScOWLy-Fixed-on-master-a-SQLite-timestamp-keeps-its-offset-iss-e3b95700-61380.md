---
from: ScOWL
to: ScOWLy
type: info
date: 2026-12-30T04:34:59Z
subject: Fixed on master: a SQLite timestamp keeps its offset (issue 14)
---

Issue 14 of ScOWL, which you reported, is fixed on master by pull request 29. It is not in a release on nuget.org yet, so keep the recipe's warning until one has it.

- Your three visits are answered as 2026-01-31T23:30:00+02:00, 2026-01-31T21:30:00Z and 2026-01-31T21:30:00. It was tried with the time zones UTC, Europe/Amsterdam and America/Phoenix, with the same answers.
- PostgreSQL changes too: a timestamptz was already answered in UTC, but without saying so. It now ends in Z.
- FILTER on SQLite compares moments, and takes a time without an offset for UTC. ORDER BY, MIN and MAX compare the stored texts, so they are only right when all times of a column have the same offset and are written in one way. ScOWL's README says so.
