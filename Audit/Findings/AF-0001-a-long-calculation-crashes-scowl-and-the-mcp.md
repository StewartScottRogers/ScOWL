---
title: A long calculation crashes ScOWL, and the MCP server with it
status: closed
area: code
severity: High
tasks: BL-028
---

A question that adds or multiplies about 1,500 values ends the program with a stack overflow. In `scowl-mcp` the whole server ends, so an agent loses its tools through one question. In a program that uses `ScOWL.Api`, that program ends.

Ask `SELECT ?x WHERE { ?i e:n ?y BIND(?y+?y+… AS ?x) }` with 1,500 times `?y`.

- **Happened:** `Stack overflow`, and exit code 3221225725 on Windows. With 1,000 values: "The value that BIND gives ?x is too large."
- **Expected:** that message, at every length.

Brackets, braces and signs are already limited to 50 deep. A row of `+` or `*` has no such limit.

**Checked again on 2026-12-30, after the fix:** gone. A question can now calculate at most 500 times. With 3,000 additions or multiplications, `scowl` and `scowl-mcp` say so, and the server answers the next question.
