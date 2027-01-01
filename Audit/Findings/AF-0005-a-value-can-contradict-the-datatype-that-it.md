---
title: A value can contradict the datatype that it is answered with
status: accepted
area: code
severity: Medium
tasks: BL-055
---

ScOWL puts the `rr:datatype` of the ontology file on whatever the column holds. From SQLite, with `--format json`:

| Column | `rr:datatype` | Answer |
|---|---|---|
| `Id`, 2 | `xsd:boolean` | `"2"^^xsd:boolean` |
| `Day`, a date | `xsd:dateTime` | `"2025-01-02"^^xsd:dateTime` |
| `Name`, a text | `xsd:integer` | `"Apple"^^xsd:integer` |

None of these is a valid value, and a program that reads the answer can fail on it. `scowl check` says that all columns are in the database, and nothing about the types.

**Expected:** `check` reports a column whose type does not fit, and `ask` converts the value or stops with an error. Only SQLite was tried.
