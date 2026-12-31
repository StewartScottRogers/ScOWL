---
title: Blank nodes and REDUCED cannot be written in a question
status: proposed
area: SPARQL
severity: Low
tasks:
---

| Asked | ScOWL says |
|---|---|
| `[] e:n ?x` | "ScOWL does not support blank nodes, lists or calculations in a question yet" |
| `_:a e:n ?x` | the same |
| `SELECT REDUCED ?x` | "expected * or a variable" |

A variable that is not in the answer does the same as a blank node, and `DISTINCT` or nothing replaces `REDUCED`.
