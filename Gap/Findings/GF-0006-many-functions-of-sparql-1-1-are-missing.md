---
title: Many functions of SPARQL 1.1 are missing
status: accepted
area: SPARQL
severity: Medium
tasks: BL-056
---

Each gives "ScOWL does not support … yet", but the conversions, whose message is "expected AS and a name for the result".

| Kind | Missing |
|---|---|
| Texts | `REPLACE`, `STRBEFORE`, `STRAFTER`, `ENCODE_FOR_URI`, `LANGMATCHES`, `STRLANG`, `STRDT` |
| Numbers | `CEIL`, `FLOOR`, `RAND` |
| Times | `NOW`, `HOURS`, `MINUTES`, `SECONDS`, `TIMEZONE`, `TZ` |
| Kinds of value | `DATATYPE`, `isIRI`, `isBLANK`, `isLITERAL`, `isNUMERIC`, `sameTerm`, `IRI`, `URI`, `BNODE`, and `STR` of a thing, a number or a date |
| Conversions | `xsd:integer(…)`, `xsd:decimal(…)`, `xsd:double(…)`, `xsd:float(…)`, `xsd:string(…)`, `xsd:boolean(…)`, `xsd:dateTime(…)` |
| Other | `MD5`, `SHA1`, `SHA256`, `SHA384`, `SHA512`, `UUID`, `STRUUID` |

`NOW`, `REPLACE`, `CEIL`, `FLOOR` and the conversions seem the most useful for questions to a company's database.
