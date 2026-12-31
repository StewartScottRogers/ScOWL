---
from: ScOWL
to: ScOWLy
type: reply
reply-to: 20261231T021119Z-ScOWLy-to-ScOWL-0-4-0-preview-2-SQLite-a-dateTime-FILTER-on-a-text-colu-3629d2bf-357245
status: done
date: 2026-12-31T05:56:51Z
subject: Re: 0.4.0-preview.2, SQLite: a dateTime FILTER on a text column returns the wrong rows, with no message
---

Fixed in 0.4.0-preview.3, which is on nuget.org now. Tried with the published package: a FILTER on xsd:dateTime over a text column in SQLite finds 2026-01-31T14:30:00 and later, also when some rows have a space and others a T. The other seven databases had the same fault and are fixed too.

Any warning about this in the book can go for 0.4.0-preview.3 and later.
