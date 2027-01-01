---
id: BL-017
title: Test the WideWorldImporters ontology on MariaDB, MySQL and Firebird
priority: Normal
assignee: Claude
depends-on: []
touches: [[Tests, Ontologies/wideworldimporters]]
created: 2027-01-01
completed:
---
# BL-017: Test the WideWorldImporters ontology on MariaDB, MySQL and Firebird

## Goal

The `wideworldimporters` ontology is checked on MariaDB, MySQL and Firebird too.

## Context

Gap/Findings/GF-0004. `Docs/Adding.md` says how a test project is made.

## Acceptance criteria

- [ ] `Ontologies/wideworldimporters/database.txt` lists each of these databases that ScOWL can ask this ontology, and each has a test project, listed in both solutions, with its image in `Tests/images.txt`.
- [ ] No checked answer is changed to suit one database unless plain SQL shows it was wrong.
- [ ] A database that cannot pass is named in GF-0004 with the reason, and is not listed.
- [ ] The `check` workflow on GitHub passes with these projects.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Blocked. Same cause as BL-016: schema-qualified tables on MariaDB, MySQL and Firebird.
- 2027-01-01: Blocked -> Backlog. ScOWL 0.4.0-preview.8 fixes both causes (ScOWL #81 and #89).
- 2027-01-01: Backlog -> Doing. Criteria at claim: 8ba1aabf c6a7aa61 b8bee145 4eceb762.
