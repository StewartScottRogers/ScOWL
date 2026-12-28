# Oracle Database Free with one dataset already loaded. scowl-nest puts load.sql beside this file; it does not stay
# in the image. Building it accepts Oracle's Free licence terms. To move to a newer version, change the digest.
FROM gvenzl/oracle-free:slim-faststart@sha256:cebd977833411a42170777d8e9ccf616a028a2bb137ae96498354ab6c7510268
ENV ORACLE_PASSWORD=Nest-Admin-1
RUN --mount=type=bind,source=.,target=/nest sh /nest/load.sh
