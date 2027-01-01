---
title: A question inside a question, and FILTER EXISTS, do not work
status: accepted
area: SPARQL
severity: High
tasks: BL-052, BL-053
---

| Asked | ScOWL says |
|---|---|
| `{ SELECT ?x WHERE { … } }` | "expected an IRI or a prefixed name, but found 'S'" |
| `FILTER EXISTS { … }` | "ScOWL does not support EXISTS yet" |

`FILTER NOT EXISTS` works. Without an inner question, nobody can ask for something about a total, such as the customers who order more than the average.
