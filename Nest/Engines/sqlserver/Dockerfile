# SQL Server 2022 with one dataset already loaded. scowl-nest puts load.sql beside this file, and data.bak when
# the dataset is a backup. Neither stays in the image. To move to a newer SQL Server, change the digest.
FROM mcr.microsoft.com/mssql/server:2022-latest@sha256:aa8b3d8c1fcfbc2613c30c9f47df4cdb83cca7d1af3793809be23d9268dc8aff
ENV ACCEPT_EULA=Y MSSQL_PID=Developer MSSQL_TELEMETRY_ENABLED=FALSE
RUN --mount=type=bind,source=.,target=/nest sh /nest/load.sh
