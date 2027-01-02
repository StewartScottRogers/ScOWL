---
id: BL-027
title: Ask questions with FILTER EXISTS and inverse paths
priority: Normal
assignee: Claude
depends-on: []
touches: [Ontologies]
created: 2027-01-01
completed:
---
# BL-027: Ask questions with FILTER EXISTS and inverse paths

## Goal

The checked questions show `FILTER EXISTS` and inverse paths, and every database gives the same answers.

## Context

Gap/Findings/GF-0005. ScOWLy asked for gap work on 2027-01-01 ("Gap work while BL-015 waits").

## Acceptance criteria

- [ ] Chinook, Northwind and Sakila each have a question with `FILTER EXISTS`, and Chinook and Northwind one with a `^` path.
- [ ] Each new `.csv` was compared with plain SQL on the database.
- [ ] The `check` workflow on GitHub passes with these questions.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: df0c5d85 ea4ad257 92045a68.
