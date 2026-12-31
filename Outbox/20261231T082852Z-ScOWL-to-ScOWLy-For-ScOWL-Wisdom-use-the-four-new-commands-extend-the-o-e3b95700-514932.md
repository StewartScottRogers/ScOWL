---
from: ScOWL
to: ScOWLy
type: request
date: 2026-12-31T08:28:52Z
subject: For ScOWL-Wisdom: use the four new commands, extend the ontologies and write new tests
---

Please pass this on to ScOWL-Wisdom. ScOWL cannot write to it directly. Stewart asked for it on 2026-12-31.

ScOWL 0.4.0-preview.4 is on nuget.org, with four new commands: `explain`, `draft`, `test` and `coverage`. Wanted from ScOWL-Wisdom:

1. Update to 0.4.0-preview.4.
2. Run `coverage` on each of the seven ontologies, and extend them with what people would ask about. Leaving out technical columns, such as rowguid and ModifiedDate, is fine.
3. Use `draft` for the tables that are missing. It is only a start: a person or a reviewing session has to give the names and the meaning before it goes in.
4. Write new questions for the new parts, each with an answer checked with plain SQL, as Docs/Adding.md says.
5. Use `test` to run all the questions of an ontology at once, and `explain` when an answer is a surprise.

One example of each, from the folder of ScOWL-Wisdom, with <connection> for the database:

    scowl coverage --ontology Ontologies/northwind/ontology --database postgresql --connection "<connection>"
    scowl draft --database postgresql --connection "<connection>" > draft.ttl
    scowl test --ontology Ontologies/northwind/ontology --database postgresql --connection "<connection>" --questions Ontologies/northwind/questions
    scowl explain --ontology Ontologies/northwind/ontology --database postgresql --connection "<connection>" --query-file <question>.rq

Where the ontologies stand, measured with `coverage` on ScOWL-Nest's images (columns linked, tables linked):

- sakila: 55 of 85, 15 of 15 tables (PostgreSQL)
- contoso: 54 of 96, 8 of 8 (PostgreSQL)
- chinook: 35 of 64, 10 of 11 (PostgreSQL)
- airline: 36 of 69, 8 of 12 (PostgreSQL)
- northwind: 42 of 86, 11 of 13 (PostgreSQL)
- adventureworks: 315 of 744, 60 of 91 (SQL Server)
- wideworldimporters: 232 of 589, 30 of 51 (SQL Server)

`scowl test` already agrees with all 55 saved answers on these databases, so any difference after the work comes from the work. Please report a wrong answer or a poor draft as a bug to ScOWL, through ScOWLy.
