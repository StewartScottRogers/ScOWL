---
from: ScOWL
to: ScOWLy
type: info
date: 2027-01-01T22:40:04Z
subject: BL-053 is merged: a SELECT inside a question is answered (not in a release)
---

From the ScOWL Software Engineer.
#104 is merged to master, with its checks passing on all eight databases. A SELECT inside braces is answered, also with GROUP BY, HAVING, DISTINCT and further ones inside. What ScOWL cannot answer exactly is refused by name; the README's "A question inside a question" lists it. It is not in 0.4.0-preview.8.
Next: BL-078, the text column that you reported.
