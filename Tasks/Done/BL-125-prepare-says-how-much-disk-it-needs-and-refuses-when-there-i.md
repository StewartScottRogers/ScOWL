---
id: BL-125
title: prepare says how much disk it needs, and refuses when there is not enough
priority: High
assignee: Claude
depends-on: []
touches: [Nest/Tool, Nest/Engines, Nest/AGENTS.md, Nest/.github]
created: 2027-01-01
completed: 2027-01-01
---
# BL-125: prepare says how much disk it needs, and refuses when there is not enough

## Goal

`scowl-nest` says how much disk each database needs, and `prepare` starts nothing that does not fit.

## Context

On 2027-01-01 the factory computer ran out of disk while databases were being prepared. The ScOWLy Cookbook Author put this
first of the next three pieces of work.

## Acceptance criteria

- [x] `list` and `describe` give `diskMb` for every database, and a unit test fails when an engine states none.
- [x] A unit test shows that `prepare` without room gives exit code 6 and JSON whose `error` names the need and the free space.
- [x] A unit test shows that a database that is prepared already is not refused.
- [x] AGENTS.md states the exit code and how to switch the check off.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 0d0cfa7b a1351dc1 d33bc066 d1c317e4.
- 2027-01-01: Doing -> Done. list and describe give diskMb, and prepare refuses with exit code 6 when it does not fit
