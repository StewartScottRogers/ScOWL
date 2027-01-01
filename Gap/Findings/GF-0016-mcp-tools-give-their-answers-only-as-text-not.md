---
title: MCP tools give their answers only as text, not as structured content
status: proposed
area: MCP
severity: Medium
tasks:
---

**Question:** can an agent or program get the values and their types, and learn without reading prose that the answer was cut short?

**How to see it:** `tools/list`, then `ask` with `SELECT ?a ?e ?u { ?a ex:v 1 BIND("" AS ?e) OPTIONAL { ?a ex:v 2 . ?a ex:v ?u } } LIMIT 1`.

**What happened:** no tool has an `outputSchema`, and no result has `structuredContent`. The answer is the CSV `a,e,u` and `http://example.com/n/1,,`, where the empty text and the missing value look the same. With more than 200 answers, only a second text block says so. `ask` has no choice of JSON, although the command line has `--format json`.

**What was expected:** `structuredContent` with the terms and their types, as in the SPARQL JSON results, a field that says there are more answers, and an `outputSchema`.

**What the standard says:** MCP 2026-07-28, Tools: a tool may return `structuredContent` and declare an `outputSchema`, and SHOULD then also return the JSON as text. The W3C CSV results format drops types, and the JSON format keeps them.

**Who would miss it:** client code that checks or processes results, and agents that must tell `"1"` from `1` or an IRI from a text.
