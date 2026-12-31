---
title: Facts in the ontology files are not part of an answer
status: proposed
area: OWL
severity: Medium
tasks:
---

- `e:Item rdfs:label "Thing" .` in a file, then `e:Item rdfs:label ?x`: "The ontology files link no table to label".
- `<http://e/i/9> a e:Item ; e:n 9 .` in a file, then `?i e:n ?x`: item 9 is not in the answer, without a message (audit finding AF-0003).

A small list, such as countries or kinds of order, has to be a table in the database.
