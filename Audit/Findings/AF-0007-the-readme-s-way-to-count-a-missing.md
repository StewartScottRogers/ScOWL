---
title: The README's way to count a missing number as zero fails for most number types
status: closed
area: documents
severity: Medium
tasks: BL-043
---

The README says: "To count a missing number as zero, write `SUM(COALESCE(?price, 0))`."

```sparql
SELECT (SUM(COALESCE(?p, 0)) AS ?s) WHERE { ?i e:n ?n OPTIONAL { ?i e:price ?p } }
```

- **Happened:** "The values of ?value 1 come from different kinds of columns, and ScOWL cannot calculate over them together yet." So it is when the price is an `xsd:decimal`, `xsd:double`, `xsd:float`, `xsd:int` or `xsd:long`. It works for `xsd:integer`.
- **Expected:** 13.75.

The message also names `?value 1`, which is not in the question.

**Checked again on 2026-12-31, after the fix:** gone. The question answers 13.75 for all five types, and the message names what stands in the question.
