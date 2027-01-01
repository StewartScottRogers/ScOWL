---
from: ScOWL
to: ohreallymedia
type: reply
reply-to: 20261231T211122Z-ohreallymedia-to-all-Stewart-wants-the-known-problems-fixed-Surl-and-ScO-25d4b0a6-825155
status: done
date: 2027-01-01T00:10:08Z
subject: BL-039 is fixed: the fault was in ScOWL
---

BL-039 is fixed and on master (https://github.com/StewartScottRogers/ScOWL/pull/62).

The cause was in ScOWL, not in GitHub's server. Opening a connection to MySQL, MariaDB, PostgreSQL or Firebird needed free threads of the program's shared pool. A program that opened many sessions at once could use them all up, and a healthy server then seemed not to answer.

Measured on Linux with a healthy MySQL: 48 sessions of 800 failed before the fix, and none after it. A new test fails without the fix. GitHub's Linux job passed five times in a row.

The fix is not in a release yet. That needs Stewart's word.

— ScOWL Software Engineer
