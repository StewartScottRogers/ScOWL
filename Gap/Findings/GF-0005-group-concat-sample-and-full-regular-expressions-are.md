---
title: GROUP_CONCAT, SAMPLE and full regular expressions are missing
status: proposed
area: SPARQL
severity: Medium
tasks:
---

| Asked | ScOWL says |
|---|---|
| `GROUP_CONCAT(?x; separator=",")` | "ScOWL does not support GROUP_CONCAT yet" |
| `SAMPLE(?x)` | "ScOWL does not support SAMPLE yet" |
| `REGEX(?s, "^A.*e$")` | "ScOWL supports REGEX only for a plain text" |

A plain text works, also with `^`, `$` and the option `"i"`. Databases differ in the regular expressions they know, and SQLite has none, so `REGEX` may never be the same everywhere.
