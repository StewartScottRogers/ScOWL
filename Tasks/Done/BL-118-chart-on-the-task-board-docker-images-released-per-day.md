---
id: BL-118
title: Chart on the task board: Docker images released per day
priority: Normal
assignee: Claude
depends-on: []
touches: [Nest/.github]
created: 2026-12-30
completed: 2026-12-30
---
# BL-118: Chart on the task board: Docker images released per day

## Goal

The live task board has a third chart, like the other two: Docker images released per day, public and private.

## Context

Stewart approved on 2026-12-30: one crate for one new image of one database (x64 and ARM64 together, extra tags add none); it counts again only when the data or build changes; the day is Arizona time; public and private images, told apart by colour. The page is public, and the private image names are already in README.md. The workflow needs read access to the package scowl-nest-private, which only Stewart can give.

## Acceptance criteria

- [x] The board page shows the chart, with the same days as the other two.
- [x] The data comes from GitHub's container registry, and the first day each image was seen is kept.
- [x] Private images are counted and drawn in their own colour.

## Notes

## Log

- 2026-12-30: Created.
- 2026-12-30: Backlog -> Doing. Criteria at claim: 70e076af 19fd9106 3bc91646.
- 2026-12-30: Doing -> Done. The chart is live; the workflow reads 25 public and 14 private images.
