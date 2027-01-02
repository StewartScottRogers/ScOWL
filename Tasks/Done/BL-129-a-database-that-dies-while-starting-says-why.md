---
id: BL-129
title: A database that dies while starting says why
priority: Normal
assignee: Claude
depends-on: []
touches: [Nest/Tool]
created: 2027-01-01
completed: 2027-01-01
---
# BL-129: A database that dies while starting says why

## Goal

When a server's container ends before it answers, the error gives its exit code and the last lines of its log.

## Context

`weekly` run 53159240305, first attempt: `verify` and `pull` of `firebird/airline` on x64 failed with "did not start answering"
14 seconds after starting, far inside the 90 seconds allowed, so the container had ended. The second attempt passed, and five
starts on Stewart's computer did too. Nobody can tell why it ended: the server is started with `--rm`, which removes the
container and its log. Start at `ContainerEngine.StartAsync` and `NestCommands.WaitAsync`.

## Acceptance criteria

- [x] A test starts a server whose command fails, and the error holds its exit code and what it printed.
- [x] No container of a set is left after that test, and a set that stops itself after its minutes still removes its containers.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 62a01dc0 9e62327f.
- 2027-01-01: Doing -> Done. A server that ends while starting now gives its exit code and last log lines in the error
