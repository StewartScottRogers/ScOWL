---
title: ASK, CONSTRUCT and DESCRIBE are missing
status: proposed
area: SPARQL
severity: Low
tasks:
---

| Asked | ScOWL says |
|---|---|
| `ASK { ?i a e:Item }` | "ScOWL does not support ASK yet" |
| `CONSTRUCT { … } WHERE { … }` | "ScOWL does not support CONSTRUCT yet" |
| `DESCRIBE <http://e/i/1>` | "ScOWL does not support DESCRIBE yet" |

`SELECT … LIMIT 1` answers what `ASK` does. `CONSTRUCT` would let ScOWL export a database as RDF.
