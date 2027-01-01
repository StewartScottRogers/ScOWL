---
title: A question that is too large for SQLite fails after the answer has begun
status: accepted
area: code
severity: Low
tasks: BL-050
---

Ask with 1,000 conditions in one `FILTER`, such as `?y=0||?y=1||…`, or 1,000 values in `IN`.

- **Happened:** the line with the names is printed, and then "Expression tree is too large (maximum depth 1000)". With 1,000 statements it is "too many FROM clause terms, max: 200". Both are SQLite's own words.
- **Expected:** a message in the words of the question, before anything is printed, as for Oracle and Firebird. The exit code is right: 1.

A table that does not exist also gives the line with the names first.
