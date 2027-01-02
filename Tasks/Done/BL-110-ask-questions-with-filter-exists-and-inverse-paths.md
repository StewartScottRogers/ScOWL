---
id: BL-110
title: Ask questions with FILTER EXISTS and inverse paths
priority: Normal
assignee: Claude
depends-on: []
touches: [Wisdom/Ontologies]
created: 2027-01-01
completed: 2027-01-01
---
# BL-110: Ask questions with FILTER EXISTS and inverse paths

## Goal

The checked questions show `FILTER EXISTS` and inverse paths, and every database gives the same answers.

## Context

Gap/Findings/GF-0022. ScOWLy asked for gap work on 2027-01-01 ("Gap work while BL-098 waits").

## Acceptance criteria

- [x] Chinook, Northwind and Sakila each have a question with `FILTER EXISTS`, and Chinook and Northwind one with a `^` path.
- [x] Each new `.csv` was compared with plain SQL on the database.
- [x] The `check` workflow on GitHub passes with these questions.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: df0c5d85 ea4ad257 92045a68.
- 2027-01-01: Doing -> Done. Five questions show FILTER EXISTS and ^ paths; every database agrees (GitHub run 53235828184, pull request #2).
