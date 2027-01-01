---
id: BL-075
title: Make an xsd:decimal of a text on MySQL and MariaDB
priority: Low
assignee: Claude
depends-on: []
touches: [Databases/MySql]
created: 2027-01-01
completed:
---
# BL-075: Make an xsd:decimal of a text on MySQL and MariaDB

## Goal

`xsd:decimal` of a text from the database is answered on MySQL and MariaDB.

## Context

BL-056 refuses it there. On one of the two servers in pull request #97, `CAST(REGEXP_REPLACE(text, ...) AS DECIMAL(28, 10))` answered 1 for "01.50", 0 for ".2026" and 2026 for "2026.0000000001", inside the UNION that ScOWL writes. The test run does not say which server, and the cause is not known. `xsd:integer` of a text was right. Find the cause against both servers before changing `Databases/MySql/ScOWL.Databases.MySql.UnitLibrary/MySqlDialect.cs`.

## Acceptance criteria

- [ ] The cause is written in the Notes, as both servers show it.
- [ ] `Answer_TextConvertedToANumber_IsThatNumberOrNone` answers its `xsd:decimal` rows on both, without `ConvertsTextsToDecimals` set to false.

## Notes

## Log

- 2027-01-01: Created.
