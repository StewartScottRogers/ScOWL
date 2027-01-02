# Firebird 5 with one dataset already loaded. scowl-nest puts load.sql beside this file; it does not stay in the image.
# To move to a newer Firebird, change the digest.
FROM firebirdsql/firebird:5@sha256:f3544a24d9dfec32ae58ad29445bf772c8bbc33a6583f62c444bd7bb4b5793cf
RUN mkdir /nest-data && chown firebird:firebird /nest-data
USER firebird
RUN --mount=type=bind,source=.,target=/nest sh /nest/load.sh
