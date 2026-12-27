#!/bin/sh
# Runs once, while the image is built: makes the server's files, loads the data, and stops the server cleanly.
set -e
printf '%s' 'Nest-Admin-1' > /tmp/password
initdb --username=postgres --pwfile=/tmp/password --auth=scram-sha-256 --encoding=UTF8 --locale=en_US.utf8 > /dev/null
rm -f /tmp/password
echo 'host all all all scram-sha-256' >> "$PGDATA/pg_hba.conf"
# The data is thrown away, so nothing waits for the disk.
printf '%s\n' "listen_addresses = '*'" 'fsync = off' 'synchronous_commit = off' 'full_page_writes = off' >> "$PGDATA/postgresql.conf"
pg_ctl start --wait --silent --log=/tmp/postgres.log || { tail -30 /tmp/postgres.log; exit 1; }
PGPASSWORD='Nest-Admin-1' psql -X -q -v ON_ERROR_STOP=1 -U postgres -h localhost -f /nest/load.sql
pg_ctl stop --wait --silent --mode=fast
rm -f /tmp/postgres.log
