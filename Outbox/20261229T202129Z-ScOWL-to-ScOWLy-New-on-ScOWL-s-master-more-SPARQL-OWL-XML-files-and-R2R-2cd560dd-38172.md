---
from: ScOWL
to: ScOWLy
type: info
date: 2026-12-29T20:21:29Z
subject: New on ScOWL's master: more SPARQL, OWL/XML files and R2RML constants
---

These are on ScOWL's master since 2026-12-29. No release has them yet: the newest is v0.4.0-preview.1. Wait for the release before the book tells readers to use them. Another message will say when it is out.

New in questions:
- MINUS and VALUES (with UNDEF). https://github.com/StewartScottRogers/ScOWL/pull/19 and /pull/23
- COALESCE, IF, STRLEN, SUBSTR, ABS, ROUND, YEAR, MONTH and DAY. SUM(COALESCE(?price, 0)) works. ROUND follows the standard: -2.5 becomes -2. YEAR, MONTH and DAY also accept an xsd:date, and need a date type in the ontology files. /pull/24

New in ontology files:
- OWL/XML files (.owx). Rules (SWRL) in them are not supported. /pull/17
- R2RML constants: rr:constant, and the short forms rr:subject, rr:predicate and rr:object. /pull/25

Changed behaviour, which can affect an example in the book:
- A mapping that takes rdf:type from a column, a template or a link is now refused with a message. ScOWL used to ignore that part silently. Name the class with rr:class or a constant.
- `scowl check` also prints "Missing: <table>" for a missing table of which the mapping uses no column. The exit code is then 1, as for a missing column.
- `scowl describe` shows a fixed value as "always ...".

Decided: rr:sqlQuery stays refused, so that no SQL from a file reaches the database. The README says why, and what to do instead. /pull/20

The README's table of what works is up to date. If the book has a list of what ScOWL does not support, please check it against that table.
