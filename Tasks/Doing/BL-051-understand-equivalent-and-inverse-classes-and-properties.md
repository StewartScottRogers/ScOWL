---
id: BL-051
title: Understand equivalent and inverse classes and properties
priority: High
assignee: Claude
depends-on: []
touches: [Ontology, Query, Mapping, README.md]
created: 2027-01-01
completed:
---
# BL-051: Understand equivalent and inverse classes and properties

## Goal

Equivalent and inverse classes and properties, and the domain and range that follow from them, add to answers.

## Context

Gap GF-0001. With `rdfs:subClassOf` and `rdfs:subPropertyOf`, which work, this is most of OWL 2 QL.

## Acceptance criteria

- [ ] Tests answer `?i a e:Q` from `owl:equivalentClass`, and `?i e:q ?x` from `owl:equivalentProperty` and from `owl:inverseOf`.
- [ ] A test answers `?i a e:Q` from `rdfs:domain` and from `rdfs:range` of a linked property.
- [ ] `RandomQuestionTests` covers equivalent and inverse statements.
- [ ] No warning is given for a statement that is now used, and the README says which are used.

## Notes

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: bcd4ac15 536e0b8d b7de7b2d 9bfeee2f.
