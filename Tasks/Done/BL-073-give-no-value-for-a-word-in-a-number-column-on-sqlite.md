---
id: BL-073
title: Give no value for a word in a number column on SQLite
priority: High
assignee: Claude
depends-on: []
touches: [Query, Databases/Sqlite]
created: 2027-01-01
completed: 2027-01-01
---
# BL-073: Give no value for a word in a number column on SQLite

## Goal

On SQLite, arithmetic, `ABS`, `ROUND`, aggregates and comparisons give no answer from a word in a column of numbers, never 0.

## Context

SQLite keeps a word such as `abc` in a `DECIMAL` column, and `HoldsTexts` goes by the declared type, so BL-055 does not refuse it. Found during BL-056: `ABS` and `ROUND` of it answer 0. `CEIL`, `FLOOR` and the conversions guard against it (`Query/ScOWL.Query.UnitLibrary/Conversions.cs`, `IsNumber`). Start with `Databases/Sqlite/ScOWL.Databases.Sqlite.UnitTests/ConversionTests.cs`. Not checked: what `+`, `SUM` and `FILTER` answer. Also not checked: arithmetic casts a column declared `xsd:integer` to a whole number, so a column of another type that holds 1.5 may count as 1 or 2 there.

## Acceptance criteria

- [x] A SQLite test with a word in a `DECIMAL` column shows that `ABS` and `ROUND` give no value.
- [x] A SQLite test shows what `+`, `SUM` and `FILTER` give for it, and none of it counts the word as 0.

## Notes

- `+` of the word gives no value, `SUM` and `AVG` leave it out, and `FILTER` drops its row, also with `<`, `>`, `!=` and `NOT IN`.
- `BOUND` of a variable bound to such a calculation is still true, though the variable has no value.
- `MAX` of the column still finds the word, and the answer is then refused by BL-055. `COUNT` counts it.
- `>`, `>=` and `!=` on a number column can no longer use its index on SQLite. `=` still can.
- A column without a type that holds 1.5 as `xsd:integer` was not looked at.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 46e81209 9f1450fb.
- 2027-01-01: Doing -> Done. SQLite gives no value for a word in a number column in calculations, totals, averages and comparisons.
