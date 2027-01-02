# Decisions

Each one says what was decided and why. Do not undo one without a new decision that names it.

1. **Agents come first** (Stewart, 2026-12-27). Files, commands and output are made for AI programming agents. People come second.
2. **Ontologies apart from databases** (Stewart, 2026-12-27). ScOWL-Nest can serve programs that know nothing of ontologies, and this repository can be read without starting anything.
3. **Only well-known databases** (Stewart, 2026-12-27). The ontologies for ScOWL's own small test databases are beside its tests.
4. **The same folder name in both repositories.** An agent that knows one finds the other without a list.
5. **Every question has a checked answer,** worked out with plain SQL. An example that nobody ran teaches agents mistakes.
6. **`check.cs` keeps its own clones** of ScOWL and ScOWL-Nest. Building in the checkouts beside this one would disturb the sessions that work there.
7. **AdventureWorks started as a copy** of ScOWL's `Samples/AdventureWorks` on 2026-12-27. ScOWL keeps its copy, because its tests use it. The two may now differ.
8. **GitHub checks the airline only when it or `check.cs` changes,** in `airline.yml` (2026-12-28). ScOWL-Nest does not publish its image of 4 GB, so every run has to build it. Replaced by 9.
9. **The ontologies are tested here, on what ScOWL-Nest and ScOWL publish** (Stewart, 2026-12-30): images, database packages and the ScOWL package, never a fresh build. It replaces the database part of `check.cs`, and 6 and 8. ScOWL-Nest still tests that its databases load.
10. **One small test project for each ontology on each database** (Stewart, 2026-12-30), so that they run side by side. To spare the computer, at most 4 light containers or 1 SQL Server run at once, each with ScOWL-Nest's memory, and Docker is used only when asked for. Oracle is tested on GitHub, on a runner for each ontology (Stewart, 2026-12-31). It needs Oracle's driver, so `SCOWL_WISDOM_DOCKER=all` does not include it.
11. **A task board like ScOWL's** (Stewart, 2026-12-30), with the tabs Tasks, Audit and Gaps, copied from ScOWL. Tasks move on `master` without pull requests, as all work here does. Since Wisdom moved into ScOWL, it has ScOWL's board and rules.
