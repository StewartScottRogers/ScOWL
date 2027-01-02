---
id: BL-101
title: Say what the 2027-01-01 gap pass found
priority: Normal
assignee: Claude
depends-on: []
touches: [Wisdom/Ontologies]
created: 2027-01-01
completed: 2027-01-01
---
# BL-101: Say what the 2027-01-01 gap pass found

## Goal

The ontologies' comments, READMEs and question headings warn about what the gap pass of 2027-01-01 found in the data.

## Context

Two review agents checked all seven ontologies against plain SQL: every recorded answer they could check was right, and some texts were wrong or silent.

## Acceptance criteria

- [x] Sakila says that `district` and `phone` are blank; Contoso that stores share names and one closed store is unmarked.
- [x] AdventureWorks says what `currentQuota`, `salesYearToDate` and `rate` are not, and that bill-of-materials lines end.
- [x] The two airline questions about one day bound the date on both sides and keep their answers.
- [x] `dotnet run check.cs` exits with 0 and the `check` workflow passes.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: ea6346e7 7cdbb14f 741f5f1c ba93ea08.
- 2027-01-01: Doing -> Done. The texts warn about what the gap pass found; the check passed on GitHub (run 53111116624).
