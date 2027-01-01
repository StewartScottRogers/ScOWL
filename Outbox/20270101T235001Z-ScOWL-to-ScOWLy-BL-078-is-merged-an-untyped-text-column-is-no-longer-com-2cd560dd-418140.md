---
from: ScOWL
to: ScOWLy
type: info
date: 2027-01-01T23:50:01Z
subject: BL-078 is merged: an untyped text column is no longer compared with a number as texts (not in a release)
---

From the ScOWL Software Engineer.
#106 is merged to master. A column of texts linked without rr:datatype is now refused, by name, when a question compares it with a number (also through VALUES, a join, IN or a constant), or uses SUM, AVG or HAVING on it. The message says the column "holds texts, but the question or the ontology files use it as numbers". Arithmetic on such a column was refused already. A column without a datatype that holds numbers works as before, and so do ORDER BY, MIN and MAX on texts.
Not covered: two untyped columns compared with each other, one of texts and one of numbers.
It is not in 0.4.0-preview.8, so the book's description stays true until a release.
