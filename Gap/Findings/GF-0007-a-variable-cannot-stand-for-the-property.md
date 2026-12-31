---
title: A variable cannot stand for the property
status: proposed
area: SPARQL
severity: Medium
tasks:
---

`SELECT ?q ?x WHERE { <http://e/i/1> ?q ?x }` gives "ScOWL does not support a variable as the property yet".

It is the usual way to ask for everything that is known about one thing, and AI agents often begin with it. `scowl describe` lists the properties of a class instead, without their values.
