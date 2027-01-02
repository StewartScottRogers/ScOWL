---
id: BL-098
title: Test the airline ontology on SQL Server, MariaDB, MySQL and Firebird
priority: Normal
assignee: Claude
depends-on: []
touches: [Wisdom/Tests, Wisdom/Ontologies/airline]
created: 2027-01-01
completed:
---
# BL-098: Test the airline ontology on SQL Server, MariaDB, MySQL and Firebird

## Goal

The `airline` ontology is checked on SQL Server, MariaDB, MySQL and Firebird too.

## Context

Gap/Findings/GF-0021. `Docs/Adding.md` says how a test project is made.

## Acceptance criteria

- [ ] `Ontologies/airline/database.txt` lists each of these databases that ScOWL can ask this ontology, and each has a test project, listed in both solutions, with its image in `Tests/images.txt`.
- [ ] No checked answer is changed to suit one database unless plain SQL shows it was wrong.
- [ ] A database that cannot pass is named in GF-0021 with the reason, and is not listed.
- [ ] The `check` workflow on GitHub passes with these projects.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 7b63a03a c6a7aa61 b8bee145 4eceb762.
- 2027-01-01: Doing -> Blocked. ScOWL-Nest's copies of airline for other engines lack the views airports, airplanes and timetable, which the ontology maps. Needs ScOWL-Nest to carry them; asked through ScOWLy.
- 2027-01-02: Blocked -> Backlog. BL-123 gave every engine the airline views
- 2027-01-02: The views are in every engine now (BL-123). Until the weekly run of 2027-01-04 publishes the new images, a test builds them.
