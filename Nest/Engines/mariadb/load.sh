#!/bin/sh
# Runs once, while the image is built: makes the server's files, loads the data, and stops the server cleanly.
set -e
mariadb-install-db --datadir=/nest-data --auth-root-authentication-method=normal --skip-test-db > /tmp/init.log 2>&1 || { tail -30 /tmp/init.log; exit 1; }
mariadbd --datadir=/nest-data --skip-networking --socket=/tmp/nest.sock > /tmp/server.log 2>&1 &
server=$!
tries=0
until mariadb -uroot --socket=/tmp/nest.sock -e 'SELECT 1' > /dev/null 2>&1; do
    tries=$((tries + 1))
    [ $tries -lt 60 ] || { tail -30 /tmp/server.log; echo 'MariaDB did not start'; exit 1; }
    sleep 1
done
mariadb -uroot --socket=/tmp/nest.sock --default-character-set=utf8mb4 < /nest/load.sql
mariadb-admin -uroot --password='Nest-Admin-1' --socket=/tmp/nest.sock shutdown
wait $server
rm -f /tmp/init.log /tmp/server.log
