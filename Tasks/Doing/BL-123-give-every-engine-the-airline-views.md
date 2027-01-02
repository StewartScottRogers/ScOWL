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

ScOWL-Wisdom's airline ontology uses the views, so it works on PostgreSQL only (BL-098). The definitions are in the
backup that `Datasets/airline/dataset.json` names. This means rebuilding every airline image, which ScOWLy asked to leave
until disk space is freed on the factory computer.

## Acceptance criteria

- [ ] `scowl-nest verify <engine>/airline` checks the three views in every engine.
- [ ] `differences` no longer calls the views PostgreSQL only.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Deferred. Needs images rebuilt, and C: has under 10 GB free
- In ScOWL-Nest it was then taken off hold, claimed and parked again before the merge: its pull request 25 is the branch BL-123-airline-views here (2027-01-02). Left to verify, as ScOWLy reported: firebird/airline on x64 was killed at start (exit 137, likely the 512 MB limit in Engines/firebird/engine.json, unproven); the postgres/airline source download timed out on x64; mariadb and firebird airline are built, not pulled, until a weekly run publishes them; 43 pull jobs were cancelled unrun.
- 2027-01-02: Deferred -> Backlog. Resumed at ScOWLy's request of 2027-01-02; image builds run on GitHub runners
- 2027-01-02: Backlog -> Doing. Verifying the two engine jobs on GitHub runners Criteria at claim: 9b37460c 07750b47.
- 2027-01-02: Resumed. C: had room, but ScOWLy allows no large local builds, so nest-weekly.yml got an input, only, and the failed jobs run on GitHub.
