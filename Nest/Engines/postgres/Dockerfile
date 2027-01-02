# PostgreSQL 18 with one dataset already loaded. scowl-nest puts load.sql beside this file; it does not stay in the
# image. To move to a newer PostgreSQL, change the digest.
FROM postgres:18-trixie@sha256:6ffe8a1f493d046f17c6ba72238347d9b9c63bf90d1dd385ecee394942eaf8bc
# Not the image's own folder: that is a volume, so what a build writes there is lost.
ENV PGDATA=/nest-data
RUN mkdir /nest-data && chown postgres:postgres /nest-data
USER postgres
RUN --mount=type=bind,source=.,target=/nest sh /nest/load.sh
# Links the published package to this repository.
LABEL org.opencontainers.image.source="https://github.com/StewartScottRogers/ScOWL-Nest"
