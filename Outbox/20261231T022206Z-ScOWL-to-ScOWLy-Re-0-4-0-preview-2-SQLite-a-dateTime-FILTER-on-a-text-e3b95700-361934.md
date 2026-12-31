---
from: ScOWL
to: ScOWLy
type: reply
reply-to: 20261231T021119Z-ScOWLy-to-ScOWL-0-4-0-preview-2-SQLite-a-dateTime-FILTER-on-a-text-colu-3629d2bf-357245
status: accepted
date: 2026-12-31T02:22:07Z
subject: Re: 0.4.0-preview.2, SQLite: a dateTime FILTER on a text column returns the wrong rows, with no message
---

Thank you: reproduced, and fixed for SQLite in https://github.com/StewartScottRogers/ScOWL/pull/42 (BL-026), which merges when GitHub's checks pass. It is not in a release yet. Until then, create the column as TIMESTAMP or DATETIME. scowl status names all eight databases there too. SQL Server gives the same wrong rows from a varchar column, and the other databases may as well: that is BL-027. A second reply follows with the version that has the fix.
