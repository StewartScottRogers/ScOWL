# One dataset already loaded. scowl-nest puts load.sql beside this file; it does not stay in the image.
# To move to a newer server, change the digest.
FROM mysql:8.4@sha256:40cbe63f35f4ebcf8261d4bf3eceabce8a7d0043fef38b36315206a0c91a60ea
# Not the image's own folder: that is a volume, so what a build writes there is lost.
RUN mkdir /nest-data && chown mysql:mysql /nest-data && printf '[mysqld]\nsql-mode=ANSI_QUOTES,NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY,NO_ZERO_DATE\ncharacter-set-server=utf8mb4\ninnodb-flush-log-at-trx-commit=0\nmysqlx=0\nskip-log-bin\n' > /etc/mysql/conf.d/nest.cnf
USER mysql
RUN --mount=type=bind,source=.,target=/nest sh /nest/load.sh
