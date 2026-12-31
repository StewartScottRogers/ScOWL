---
title: OWL statements that ScOWL cannot use are skipped without a word
status: closed
area: code
severity: High
tasks: BL-030
---

The README says: "Anything not supported is refused with a message that names it. ScOWL never skips it silently." That holds for questions and R2RML, and not for OWL.

Add one of these lines to `Audit/Trial/trial.ttl`, and ask:

| Line | Question | Answer | By OWL |
|---|---|---|---|
| `e:parent a owl:SymmetricProperty .` | `<http://e/i/1> e:parent ?x` | nothing | item 2 |
| `e:parent a owl:TransitiveProperty .` | `<http://e/i/4> e:parent ?x` | item 3 | items 3, 2 and 1 |
| `<http://e/i/9> a e:Item ; e:n 9 .` | `?i e:n ?x` | 1 to 4 | also 9 |

An `owl:equivalentClass` or `rdfs:domain` is skipped too when something else links the class to a table. An answer is then incomplete, and nobody can see it. `scowl check` says nothing either.

**Expected:** a warning that names the statement, or support for it (see the gaps about OWL).

**Checked again on 2026-12-30, after the fix:** gone. Each of the three lines now gives a warning that names the statement, its file and its line, in `scowl` and in `scowl-mcp`. The answers themselves are still incomplete, which the gaps about OWL are for.
