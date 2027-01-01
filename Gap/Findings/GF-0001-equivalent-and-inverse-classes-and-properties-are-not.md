---
title: Equivalent and inverse classes and properties are not understood
status: accepted
area: OWL
severity: High
tasks: BL-051
---

Add a line to `Audit/Trial/trial.ttl`, and ask for `?i a e:Q` or `?i e:q ?x`:

- `e:Q owl:equivalentClass e:Item .`
- `e:q owl:equivalentProperty e:n .`
- `e:q owl:inverseOf e:parent .`
- `e:n rdfs:domain e:Q .` and `e:parent rdfs:range e:Q .`

**Happened:** "The ontology files link no table to Q". **Expected:** the items. Together with `rdfs:subClassOf` and `rdfs:subPropertyOf`, which work, these are most of OWL 2 QL, the part of OWL that is made for databases.
