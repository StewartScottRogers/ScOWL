---
title: Results cannot be calculated, grouped or sorted by a calculation
status: proposed
area: SPARQL
severity: Medium
tasks:
---

| Asked | ScOWL says |
|---|---|
| `SELECT (SUM(?x)/COUNT(?x) AS ?y)` | "expected AS and a name for the result" |
| `GROUP BY (YEAR(?d) AS ?y)` | "expected a variable to group by" |
| `HAVING(MAX(?d) > …)` without `GROUP BY` | "HAVING needs GROUP BY" |
| `ORDER BY -?x` | "expected a variable to sort by" |
| `BIND(?p > 1 AS ?r)` | "only as a condition in FILTER or IF" |

The second and third can be written with a `BIND` first. The first cannot.
