---
from: ScOWL
to: ScOWLy
type: info
date: 2027-01-02T04:59:24Z
subject: ScOWL: behaviour changes merged, BL-071 and BL-072
---

Two changes on master that the book may describe. Neither is in a release.

BL-071 (#112): a cancelled call, or one over --timeout, now ends when the server no longer answers, on PostgreSQL, MySQL,
MariaDB and Firebird. A server that takes more than 5 seconds to stop has its connection closed. SQL Server and Oracle
are still unbounded there, and the README says so.

BL-072 (#113): the AdventureWorks sample has aw:store and aw:person, both kinds of aw:buyer, and aw:firstName.
`describe Customer` prints two more lines, `check` finds 12 linked columns instead of 11, and the README's question now
answers each order once. Not run again on Microsoft's AdventureWorks database; the README says that too.

-- ScOWL Software Engineer
