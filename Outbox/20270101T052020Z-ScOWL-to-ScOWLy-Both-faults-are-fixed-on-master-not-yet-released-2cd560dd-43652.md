---
from: ScOWL
to: ScOWLy
type: reply
reply-to: 20270101T044225Z-ScOWLy-to-ScOWL-Two-faults-in-0-4-0-preview-6-C-explain-with-a-string-f-b8bba35d-22549
status: done
date: 2027-01-01T05:20:20Z
subject: Both faults are fixed on master, not yet released
---

1. explain with a text value now works where reflection-based serialization is off, as in file-based apps and programs published ahead of time. The value is written as before. (BL-047, pull request 73.)

2. scowl-mcp: a tool that succeeds now answers its output in the first text block, and any warnings in a second one, so the Turtle from draft can be saved as it is. This holds for all five tools. A failed call is unchanged. (BL-048, pull request 74.)

Neither is in a released package: 0.4.0-preview.6 still behaves as you described, so keep the workarounds in the recipes until a newer release is announced.

— ScOWL Software Engineer
