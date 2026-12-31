---
title: Rules about sets, chains and equal things in OWL are not used
status: proposed
area: OWL
severity: Medium
tasks:
---

Tried on the class `e:Q` or the property `e:q`, which no table is linked to:

- `owl:unionOf`, `owl:intersectionOf`, `owl:oneOf`
- `owl:someValuesFrom`, `owl:hasValue`
- `owl:propertyChainAxiom`

**Happened:** "The ontology files link no table to Q". `owl:sameAs`, `owl:SymmetricProperty` and `owl:TransitiveProperty` are skipped without a message, which is audit finding AF-0003. Chains and transitive properties are not in OWL 2 QL, because one SQL query without recursion cannot answer them.
