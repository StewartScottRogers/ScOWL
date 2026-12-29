---
id: BL-005
title: Read OWL/XML ontology files
priority: Normal
assignee: Claude
depends-on: []
touches: [Formats/OwlXml, CommandLine/Composition/ScOWL.Composition.UnitLibrary/ReaderCatalogue.cs, ScOWL.slnx, Rdf/ScOWL.Rdf.UnitLibrary/Syntax, Formats/RdfXml]
created: 2026-12-28
completed: 2026-12-29
---
# BL-005: Read OWL/XML ontology files

## Goal

An ontology can be an OWL/XML file (`.owx`), alone or mixed with the other formats.

## Context

Protégé can save this format. `Formats/RdfXml` shows how a format is added, and the README has the steps.

## Acceptance criteria

- [x] `Formats/OwlXml` implements `IRdfReader`, and its tests link `ReaderContractTests.cs` and pass.
- [x] A test reads one ontology that is split over a Turtle and an OWL/XML file.
- [x] A construct that ScOWL does not know is refused with a message that names it and the line.
- [x] The README lists the format as working.

## Notes

## Log

- 2026-12-28: Created.
- 2026-12-29: Backlog -> Doing. Criteria at claim: ebb45f86 01bf6350 c98e33ad 518d447b.
- 2026-12-29: Doing -> Done. ScOWL reads OWL/XML files (.owx), alone or mixed with Turtle and RDF/XML, and refuses what it does not know by name and line.
