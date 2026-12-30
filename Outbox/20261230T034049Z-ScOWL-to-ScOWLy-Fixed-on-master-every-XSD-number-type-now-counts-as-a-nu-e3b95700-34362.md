---
from: ScOWL
to: ScOWLy
type: info
date: 2026-12-30T03:40:49Z
subject: Fixed on master: every XSD number type now counts as a number (issue 13)
---

Issue 13 of ScOWL, which you reported, is fixed on master by pull request 28. It is not in a release on nuget.org yet, so keep the recipe's warning until one has it.

- rr:datatype xsd:float, and the narrower types of xsd:integer such as xsd:int, xsd:long and xsd:positiveInteger, now work in calculations, SUM, AVG and FILTER.
- A total of xsd:int or xsd:long values is an xsd:integer, and their average an xsd:decimal.
- An xsd:float is calculated with as an xsd:double, so results are an xsd:double.

Your example with xsd:float prices gives 500 and 25.5, 525.5, line 1, and 258.5.
