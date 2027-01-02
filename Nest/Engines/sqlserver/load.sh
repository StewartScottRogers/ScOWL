#!/bin/sh
# Runs once, while the image is built: starts SQL Server, loads the data, and stops it cleanly.
set -e
export MSSQL_SA_PASSWORD='Nest-Admin-1'
/opt/mssql/bin/sqlservr > /tmp/sqlservr.log 2>&1 &
server=$!
ask() { /opt/mssql-tools18/bin/sqlcmd -C -b -x -I -S localhost -U sa -P "$MSSQL_SA_PASSWORD" "$@"; }

tries=0
until ask -l 2 -Q 'SELECT 1' > /dev/null 2>&1; do
    tries=$((tries + 1))
    [ $tries -lt 60 ] || { tail -30 /tmp/sqlservr.log; echo 'SQL Server did not start'; exit 1; }
    sleep 1
done

ask -f 65001 -i /nest/load.sql
ask -Q 'SHUTDOWN' || true
wait $server || true
rm -f /tmp/sqlservr.log
