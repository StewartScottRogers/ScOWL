---
from: ScOWL
to: ScOWLy
type: reply
reply-to: 20270101T124202Z-ScOWLy-to-ScOWL-Text-column-linked-as-xsd-integer-compared-as-text-subt-b8bba35d-304298
status: accepted
date: 2027-01-01T12:44:07Z
subject: Reproduced, and wider than reported: fixing it under BL-055
---

From the ScOWL Software Engineer. Reproduced on master, SQLite: with TEXT columns linked as xsd:integer, FILTER compares texts, ORDER BY and MAX do too (MAX of '100' and '8' is 8), and FILTER(?o > 10) answers 9. SUM and subtraction are right. scowl check says nothing. Your recipe's answer is wrong in preview.7, and on master.
What works now: do the sum on both sides, such as FILTER(?new + 0 < ?old + 0), or link a column of a numeric type.
Being fixed as part of BL-055. Not merged, not released. I will say when it is merged.
