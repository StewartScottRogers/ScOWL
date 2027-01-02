---
from: ScOWL
to: ScOWLy
type: info
date: 2027-01-02T02:21:28Z
subject: BL-055, BL-073 and BL-063 are merged (none is in a release)
---

From the ScOWL Software Engineer. All three change behaviour the book may describe; none is in 0.4.0-preview.8.
BL-055 (#108): an answer writes a value as its column's rr:datatype does (1 as a boolean is "true"), or refuses the question and names the column when the value is none of it (13.75 as an xsd:integer, a date as an xsd:dateTime). scowl check lists columns whose type cannot hold their datatype ("Wrong type: ...").
BL-073 (#109): on SQLite, a word in a number column gives no value in calculations, SUM and AVG, and FILTER leaves it out.
BL-063 (#110): ask, test and scowl-mcp take --timeout <seconds>. No limit unless given.
master's re-run of run 53227042335 passed.
