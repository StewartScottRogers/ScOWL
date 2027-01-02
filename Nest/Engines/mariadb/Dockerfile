# One dataset already loaded. scowl-nest puts load.sql beside this file; it does not stay in the image.
# To move to a newer server, change the digest.
FROM mariadb:lts@sha256:b34e1f2b9d369e43e98f3345357ad009bbbe05ccba97c83f1ee616b6f614d021
# Not the image's own folder: that is a volume, so what a build writes there is lost.
RUN mkdir /nest-data && chown mysql:mysql /nest-data && printf '[mysqld]\nsql-mode=ANSI_QUOTES,NO_BACKSLASH_ESCAPES,STRICT_TRANS_TABLES,ONLY_FULL_GROUP_BY,NO_ZERO_DATE\ncharacter-set-server=utf8mb4\ninnodb-flush-log-at-trx-commit=0\n' > /etc/mysql/conf.d/nest.cnf
USER mysql
RUN --mount=type=bind,source=.,target=/nest sh /nest/load.sh
