---
title: Some of R2RML is missing
status: proposed
area: R2RML
severity: Medium
tasks:
---

| Asked | ScOWL says |
|---|---|
| `rr:column in a rr:subjectMap` | "ScOWL does not support rr:column here yet" |
| `rr:termType` | the same, with its name. So IRIs from a column, texts from a template and blank nodes do not work |
| `rr:predicateMap with rr:column` | the same |
| `rr:graph` | the same, and `GRAPH`, `FROM` and `SERVICE` are missing in questions too |
| `rr:inverseExpression` | the same |

`rr:termType rr:IRI` on a column is the one that a database with web addresses needs. `rr:sqlQuery` is refused on purpose (BL-007), so it is not a gap.
