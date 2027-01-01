---
id: BL-067
title: Find a table by its whole dotted name where there is no such schema
priority: High
assignee: Claude
depends-on: []
touches: [Databases/Sql, Databases, README.md]
created: 2027-01-01
completed: 2027-01-01
---
# BL-067: Find a table by its whole dotted name where there is no such schema

## Goal

A table written as `"Person.Address"` is found on a database where that whole name is the table's name.

## Context

Asked by ScOWL-Wisdom through ScOWLy: ScOWL-Nest's Firebird and file databases have no schema `Person`. `NameResolver` looks up by the last part only.

## Acceptance criteria

- [x] A test finds a table named `Person.Address` when no table `Address` in a schema `Person` exists, and takes the schema's table when both exist.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: ee39d1fa.
- 2027-01-01: Doing -> Done. A table whose whole name has a dot is found where there is no such schema and table.
