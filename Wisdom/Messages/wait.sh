#!/bin/bash
# Waits until a new message arrives, then ends, so that the Claude session that runs it in the background is woken.
# Start it again after each time it ends. messages.sh is shared with the other repositories; this file is not.
cd "$(dirname "$0")/.." || exit 1
ids() { sh Messages/messages.sh check </dev/null 2>/dev/null | grep -oE '[0-9]{8}T[0-9]{6}Z-[^ ]+' | sort; }
seen=$(ids)
while :; do
  sleep 60
  sh Messages/messages.sh sync </dev/null
  new=$(comm -13 <(echo "$seen") <(ids))
  [ -n "$new" ] && { echo "NEW MESSAGES:"; echo "$new"; break; }
done
