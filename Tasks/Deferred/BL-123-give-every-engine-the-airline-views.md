---
id: BL-123
title: Give every engine the airline views
priority: Normal
assignee: Claude
depends-on: []
touches: [Nest/Datasets, Nest/Engines, Nest/Tool]
created: 2027-01-01
completed:
---
# BL-123: Give every engine the airline views

## Goal

`bookings.airports`, `bookings.airplanes` and `bookings.timetable` can be queried in every engine.

## Context

ScOWL-Wisdom's airline ontology uses the views, so it works on PostgreSQL only (their BL-125). The definitions are in the
backup that `Datasets/airline/dataset.json` names. This means rebuilding every airline image, which ScOWLy asked to leave
until disk space is freed on the factory computer.

## Acceptance criteria

- [ ] `scowl-nest verify <engine>/airline` checks the three views in every engine.
- [ ] `differences` no longer calls the views PostgreSQL only.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Deferred. Needs images rebuilt, and C: has under 10 GB free
