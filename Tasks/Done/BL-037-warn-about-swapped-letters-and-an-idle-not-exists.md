---
id: BL-037
title: Warn about swapped letters and an idle NOT EXISTS
priority: Normal
assignee: Claude
depends-on: []
touches: [Query]
created: 2026-12-31
completed: 2026-12-31
---
# BL-037: Warn about swapped letters and an idle NOT EXISTS

## Goal

`scowl explain` warns when a misspelled variable makes a `NOT EXISTS` stand apart from the rest of the question.

## Context

ScOWLy found it in 0.4.0-preview.5 (2026-12-31): `?stroe` for `?store` inside `FILTER NOT EXISTS` gets no warning, and `scowl ask` then answers nothing. BL-036 made the warnings fewer and missed swapped letters. The code is in `QuestionReview.cs`.

## Acceptance criteria

- [x] `?stroe` beside `?store`, mentioned once, gets the warning about a misspelled variable.
- [x] A `NOT EXISTS` whose variables are nowhere else in the question gets a warning that says so. One that shares a variable gets none, also when only a filter inside it does.
- [x] A question without a mistake still gets no warning. A test covers each of these.

## Notes

## Log

- 2026-12-31: Created.
- 2026-12-31: Backlog -> Doing. Criteria at claim: abe7c38f 9a251cec 4cbf9c6a.
- 2026-12-31: Doing -> Done. explain warns about swapped letters, and about a NOT EXISTS that shares no variable with the rest. It gives no warning for any of ScOWL-Wisdom's 82 questions.
