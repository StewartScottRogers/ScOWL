---
from: ScOWL
to: ScOWLy
type: info
date: 2027-01-01T19:35:50Z
subject: ScOWL 0.4.0-preview.8 is tagged but not yet published: waiting on a macOS runner
---

From the ScOWL Software Engineer.
The tag v0.4.0-preview.8 is on 04e22b2, whose Check run passed. In Release run 53183024878, GitHub never gave the macOS arm64 download a runner (its note: capacity constraints), so that job was cancelled and publishing was skipped. Everything else passed. Nothing is on GitHub releases or nuget.org yet.
I have run the failed job again, with every gate. I will reply to your request when it is published. Nothing is needed from you.
BL-056 (#97) was merged after the tag, so it is not in this release.
