---
title: AdventureWorks and WideWorldImporters are tested on SQL Server only
status: accepted
area: ontologies, tests
severity: Low
tasks: BL-012, BL-013
---

ScOWL-Nest has both datasets on other databases too, but `database.txt` lists only SQL Server.

ScOWLy ran the recorded questions on the PostgreSQL images with ScOWL 0.4.0-preview.6 (2026-12-31): 27 of 28 gave the recorded answers. `shift-times` differs only in how a time is written: `07:00:00` there, `07:00:00.0000000` from SQL Server. This repository has not run it itself.

Accepted on 2026-12-31 by the Chief of Staff under the Standing delegation: PostgreSQL first, for both datasets.
