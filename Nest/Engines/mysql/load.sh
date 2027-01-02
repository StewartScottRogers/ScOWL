#!/bin/sh
# Runs once, while the image is built: makes the server's files, loads the data, and stops the server cleanly.
set -e
mysqld --initialize-insecure --datadir=/nest-data > /tmp/init.log 2>&1 || { tail -30 /tmp/init.log; exit 1; }
mysqld --datadir=/nest-data --skip-networking --socket=/tmp/nest.sock > /tmp/server.log 2>&1 &
server=$!
tries=0
until mysql -uroot --socket=/tmp/nest.sock -e 'SELECT 1' > /dev/null 2>&1; do
    tries=$((tries + 1))
    [ $tries -lt 90 ] || { tail -30 /tmp/server.log; echo 'MySQL did not start'; exit 1; }
    sleep 1
done
mysql -uroot --socket=/tmp/nest.sock --default-character-set=utf8mb4 < /nest/load.sql
mysqladmin -uroot --password='Nest-Admin-1' --socket=/tmp/nest.sock shutdown
wait $server
rm -f /tmp/init.log /tmp/server.log
