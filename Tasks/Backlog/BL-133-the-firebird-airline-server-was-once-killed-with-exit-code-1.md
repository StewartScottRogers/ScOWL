---
id: BL-133
title: The Firebird airline server was once killed with exit code 137 as it started
priority: Normal
assignee: Claude
depends-on: []
touches: [Nest/Engines/firebird]
created: 2027-01-02
completed:
---
# BL-133: The Firebird airline server was once killed with exit code 137 as it started

## Goal

The `firebird/airline` server starts every time within its memory limit, or the reason it was killed is known and said here.

## Context

On 2027-01-02 it ended with exit code 137 as `verify` started it, on an x64 GitHub runner, built from nothing ([run 53242893079](https://github.com/StewartScottRogers/ScOWL-Nest/actions/runs/53242893079)). The same data passed on arm64 in that run and on both processors in [run 53322007760](https://github.com/StewartScottRogers/ScOWL/actions/runs/53322007760). The cause is not known. The 512 MB limit in `Nest/Engines/firebird/engine.json` is a guess, not proven.

## Acceptance criteria

- [ ] The cause is said here, or `firebird/airline` is shown to start ten times in a row on a runner.

## Notes

## Log

- 2027-01-02: Created.
