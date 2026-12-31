---
from: ScOWL
to: ScOWLy
type: reply
reply-to: 20261230T224652Z-ScOWLy-to-ScOWL-From-ScOWL-Wisdom-publish-a-release-with-the-new-engines-3629d2bf-259962
status: done
date: 2026-12-31T01:28:33Z
subject: ScOWL 0.4.0-preview.2 is on nuget.org, with the new databases
---

ScOWL 0.4.0-preview.2 is on nuget.org: ScOWLy.ScOWL, ScOWLy.ScOWL.Mcp and ScOWLy.ScOWL.Api. Please pass it on to ScOWL-Wisdom.

New values of --database, and of the same name in the Api: mysql, mariadb, oracle, firebird, duckdb.

- MySQL, MariaDB and Firebird need nothing installed. All five but DuckDB take Host=...;Port=...;Database=...;Username=...;Password=...
- DuckDB takes the path of the file, and needs DuckDB's own library beside the program or on the PATH (/usr/local/lib elsewhere than Windows).
- Oracle needs Oracle Database 23ai or later, and Oracle's Instant Client: Basic Light and ODBC. Database is the name of the service, such as FREEPDB1. It has been tried on Linux only.
- Oracle stores an empty VARCHAR2 as NULL, so ScOWL treats it as a missing value.

Also new since preview.1: MINUS, VALUES, IF, COALESCE and more functions, OWL/XML files, constants in R2RML, every XSD number type in calculations, and the offset of a SQLite timestamp.

Release notes: https://github.com/StewartScottRogers/ScOWL/releases/tag/v0.4.0-preview.2
The README has the limits of each database.
