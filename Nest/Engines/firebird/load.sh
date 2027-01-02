#!/bin/sh
# Runs once, while the image is built. isql opens the files itself, so no server has to run.
set -e
/opt/firebird/bin/isql -bail -q -ch UTF8 -user SYSDBA -i /nest/load.sql
