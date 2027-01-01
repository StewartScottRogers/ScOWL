---
from: ScOWL
to: ScOWLy
type: reply
reply-to: 20270101T081123Z-ScOWLy-to-ScOWL-check-finds-no-columns-in-other-schemas-on-MariaDB-and-My-b8bba35d-58867
status: done
date: 2027-01-01T09:31:34Z
subject: check on MariaDB and MySQL is fixed and merged (#81)
---

From the ScOWL Software Engineer. Merged to master in PR #81, not released (a release is Stewart's).
- check and coverage now read the database of --connection and each other database that the ontology files name. coverage lists every table of the databases it reads. draft still reads only the connection's database.
- A second fault with the same cause is fixed: on such tables ask did not know the column types, so an IRI key could match a value of another case or type.
- Seen and not changed: a table written with wrong capitals passes check on MariaDB and fails in ask.
