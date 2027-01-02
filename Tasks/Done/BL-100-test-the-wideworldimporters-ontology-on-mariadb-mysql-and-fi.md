---
id: BL-100
title: Test the WideWorldImporters ontology on MariaDB, MySQL and Firebird
priority: Normal
assignee: Claude
depends-on: []
touches: [Wisdom/Tests, Wisdom/Ontologies/wideworldimporters]
created: 2027-01-01
completed: 2027-01-01
---
# BL-100: Test the WideWorldImporters ontology on MariaDB, MySQL and Firebird

## Goal

The `wideworldimporters` ontology is checked on MariaDB, MySQL and Firebird too.

## Context

Gap/Findings/GF-0021. `Docs/Adding.md` says how a test project is made.

## Acceptance criteria

- [x] `Ontologies/wideworldimporters/database.txt` lists each of these databases that ScOWL can ask this ontology, and each has a test project, listed in both solutions, with its image in `Tests/images.txt`.
- [x] No checked answer is changed to suit one database unless plain SQL shows it was wrong.
- [x] A database that cannot pass is named in GF-0021 with the reason, and is not listed.
- [x] The `check` workflow on GitHub passes with these projects.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Blocked. Same cause as BL-099: schema-qualified tables on MariaDB, MySQL and Firebird.
- 2027-01-01: Blocked -> Backlog. ScOWL 0.4.0-preview.8 fixes both causes (ScOWL #81 and #89).
- 2027-01-01: Backlog -> Doing. Criteria at claim: 8ba1aabf c6a7aa61 b8bee145 4eceb762.
- 2027-01-01: Doing -> Done. wideworldimporters is tested on MariaDB, MySQL and Firebird too; all pass, no answer changed (GitHub run 53205083216, pull request #1).
