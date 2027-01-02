---
id: BL-099
title: Test the AdventureWorks ontology on MariaDB, MySQL and Firebird
priority: Normal
assignee: Claude
depends-on: []
touches: [Wisdom/Tests, Wisdom/Ontologies/adventureworks]
created: 2027-01-01
completed: 2027-01-01
---
# BL-099: Test the AdventureWorks ontology on MariaDB, MySQL and Firebird

## Goal

The `adventureworks` ontology is checked on MariaDB, MySQL and Firebird too.

## Context

Gap/Findings/GF-0021. `Docs/Adding.md` says how a test project is made.

## Acceptance criteria

- [x] `Ontologies/adventureworks/database.txt` lists each of these databases that ScOWL can ask this ontology, and each has a test project, listed in both solutions, with its image in `Tests/images.txt`.
- [x] No checked answer is changed to suit one database unless plain SQL shows it was wrong.
- [x] A database that cannot pass is named in GF-0021 with the reason, and is not listed.
- [x] The `check` workflow on GitHub passes with these projects.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: e72b188f c6a7aa61 b8bee145 4eceb762.
- 2027-01-01: Doing -> Blocked. scowl check does not see other schemas on MariaDB and MySQL (ScOWL, reported through ScOWLy); Firebird has no schemas. The 15 questions pass on MariaDB and MySQL.
- 2027-01-01: Blocked -> Backlog. ScOWL 0.4.0-preview.8 fixes both causes (ScOWL #81 and #89).
- 2027-01-01: Backlog -> Doing. Criteria at claim: e72b188f c6a7aa61 b8bee145 4eceb762.
- 2027-01-01: Doing -> Done. adventureworks is tested on MariaDB, MySQL and Firebird too; all 20 tests pass on each, no answer changed (GitHub run 53201852516).
