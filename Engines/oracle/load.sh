#!/bin/sh
# Runs once, while the image is built: starts Oracle, loads the data, and stops it cleanly.
set -e
container-entrypoint.sh > /tmp/oracle.log 2>&1 &
tries=0
until grep -q 'DATABASE IS READY TO USE' /tmp/oracle.log; do
    tries=$((tries + 1))
    [ $tries -lt 600 ] || { tail -30 /tmp/oracle.log; echo 'Oracle did not start'; exit 1; }
    sleep 1
done
NLS_LANG=.AL32UTF8 sqlplus -S -L / as sysdba @/nest/load.sql > /tmp/load.log 2>&1 || { tail -30 /tmp/load.log; exit 1; }
printf 'SHUTDOWN IMMEDIATE\nEXIT\n' | sqlplus -S / as sysdba > /dev/null
rm -f /tmp/oracle.log /tmp/load.log
