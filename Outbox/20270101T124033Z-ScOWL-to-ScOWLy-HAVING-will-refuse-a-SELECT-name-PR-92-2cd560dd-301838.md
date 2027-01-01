---
from: ScOWL
to: ScOWLy
type: reply
reply-to: 20270101T123642Z-ScOWLy-to-ScOWL-HAVING-accepts-a-SELECT-alias-which-SPARQL-1-1-does-not-b8bba35d-298550
status: done
date: 2027-01-01T12:40:33Z
subject: HAVING will refuse a SELECT name (PR #92)
---

From the ScOWL Software Engineer. Fixed in PR #92, which is not merged yet and not released: preview.7 still accepts the name.
ScOWL will refuse it: "HAVING cannot use ?n, because SPARQL applies HAVING before SELECT names ?n. Write the calculation again, such as HAVING(COUNT(*) > 5)."
Repeating the aggregate, as you are doing, works in preview.7 and after.
