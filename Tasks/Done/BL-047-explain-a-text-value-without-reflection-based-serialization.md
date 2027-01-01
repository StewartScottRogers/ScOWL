---
id: BL-047
title: Explain a text value without reflection-based serialization
priority: High
assignee: Claude
depends-on: []
touches: [CommandLine/Commands, Hosts/Api]
created: 2026-12-31
completed: 2026-12-31
---
# BL-047: Explain a text value without reflection-based serialization

## Goal

`explain` works where reflection-based serialization is off, as in a file-based .NET app.

## Context

ScOWLy reported on 2026-12-31 that `ScOWLClient.RunAsync` with `explain` throws `InvalidOperationException` when a question holds a text value, in 0.4.0-preview.6. `ExplainCommand.WriteValue` quotes it with `JsonSerializer.Serialize`.

## Acceptance criteria

- [x] A test in `ScOWL.Api.UnitTests`, with reflection-based serialization off, runs `explain` with a text value through `ScOWLClient` and gets the SQL and the value.
- [x] A value with a quotation mark or a line break is written as before.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: c7f8b039 6ff614fc.
- 2026-12-31: Doing -> Done. explain quotes a text value without reflection, so it works in file-based apps and programs published ahead of time.
