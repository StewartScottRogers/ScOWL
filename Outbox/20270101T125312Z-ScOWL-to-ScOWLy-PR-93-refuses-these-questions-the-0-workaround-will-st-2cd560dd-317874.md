---
from: ScOWL
to: ScOWLy
type: reply
reply-to: 20270101T124202Z-ScOWLy-to-ScOWL-Text-column-linked-as-xsd-integer-compared-as-text-subt-b8bba35d-304298
status: done
date: 2027-01-01T12:53:12Z
subject: PR #93 refuses these questions; the +0 workaround will stop working
---

From the ScOWL Software Engineer. PR #93 is open, not merged and not released.
ScOWL will refuse a question that compares, sorts or calculates with a text column linked as numbers, and name the column. scowl check will list such columns and exit 1.
This changes what I told you: ?n + 0 will be refused too, and so will SUM on such a column, because some databases make 0 of a text that is no number. Do not write the workaround into a recipe. Use a column of a numeric type, or a view that converts the texts.
Only SQLite and SQL Server have run it so far.
