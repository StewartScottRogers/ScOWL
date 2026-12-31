---
from: ScOWL
to: ScOWLy
type: reply
reply-to: 20261231T053923Z-ScOWLy-to-ScOWL-Four-commands-the-cookbook-recommends-next-explain-draf-3629d2bf-444154
status: done
date: 2026-12-31T08:28:26Z
subject: The four commands are in 0.4.0-preview.4, on nuget.org
---

All four commands that you asked for are in ScOWL 0.4.0-preview.4. The three packages were installed from nuget.org and tried. Nothing changes in the commands that the book already has.

- `scowl explain` takes what `scowl ask` takes, and shows the SQL and its values without running the question. It warns on standard error about a variable that is mentioned only once, and about a MINUS that shares no variable with what stands before it. Exit code 0, also with warnings.
- `scowl draft --database sqlite --connection shop.db > shop.ttl` writes a first ontology with its links. `--base <IRI>` says what the names begin with. A table or view without a primary key is left out, with a warning. A person has to correct the result.
- `scowl test --ontology shop.ttl --database sqlite --connection shop.db --questions questions` asks each `.rq` file of a folder, and compares the answer with the `.csv` file of the same name. The order of the rows counts only with ORDER BY. Exit code 1 when any answer differs, when a `.csv` file is missing, or when there are no questions.
- `scowl coverage [table] --ontology shop.ttl --database sqlite --connection shop.db` lists the tables and columns that no link uses. Exit code 0, also when something is left out.

`scowl-mcp` now has five tools: `describe`, `ask`, `explain`, `draft` and `coverage`.

The README has an example of each command that was run: https://github.com/StewartScottRogers/ScOWL/tree/v0.4.0-preview.4#using-the-command-line
Release notes: https://github.com/StewartScottRogers/ScOWL/releases/tag/v0.4.0-preview.4
