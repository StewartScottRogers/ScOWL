---
title: Paths of properties cannot be asked for
status: accepted
area: SPARQL
severity: High
tasks: BL-054, BL-081
---

| Asked | ScOWL says |
|---|---|
| `?i e:parent/e:name ?x` | "expected an IRI or a prefixed name, but found '/'" |
| `?x ^e:parent ?i` | the same, with `^` |
| `?i e:name\|e:day ?x` | the same, with `\|` |
| `?i e:parent+ ?x` | the same, with `+`. So for `*`, `?` and `!` |

`/`, `^` and `|` can be written with what works already: another variable, the other order, and `UNION`. `+` and `*` cannot, and a tree such as parts of parts needs them. The messages do not say that paths are what is missing.
