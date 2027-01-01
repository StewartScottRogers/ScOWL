---
id: BL-077
title: Release 0.4.0-preview.8
priority: High
assignee: claude
depends-on: []
touches: [CommandLine/**, Hosts/Mcp/**]
created: 2027-01-01
completed: 2027-01-01
---
# BL-077: Release 0.4.0-preview.8

## Goal

ScOWL 0.4.0-preview.8 is on GitHub and nuget.org.

## Context

Approved: Stewart, 2027-01-01, in the Chief of Staff's session: "yes, release ScOWL 0.4.0-preview.8" (ScOWLy's message 20270101T161413Z). It covers that release and nothing else.

## Acceptance criteria

- [x] The tag `v0.4.0-preview.8` is on a commit of `master` whose checks passed, and the Release run published it.
- [x] ScOWLy is told, and ScOWL-Wisdom hears of it through ScOWLy.

## Notes

Stopped when Stewart closed the factory on 2027-01-01. Nothing was tagged or published.

- On `master`: #92, #93, #94 and #95.
- Open: #99, the version change. It waited for a macOS runner. Merge it when its checks pass.
- Then: see that the Check run passed on `master`'s newest commit, and push an annotated tag `v0.4.0-preview.8` ("ScOWL 0.4.0-preview.8"). The tag publishes.
- Then reply to the message, which is claimed.
- #97 (BL-056) stays a draft until the tag is pushed, so that it is not in this release. Its checks passed.

## Log

- 2027-01-01: Created.
- 2027-01-01: Backlog -> Doing. Criteria at claim: 2d9f2214 8b1a3997.
- 2027-01-01: Doing -> Done. ScOWL 0.4.0-preview.8 is on GitHub and nuget.org (Release run 53183024878, attempt 4; only the macOS job was re-run, for lack of a runner). ScOWLy is told, and asked to pass it to ScOWL-Wisdom.
