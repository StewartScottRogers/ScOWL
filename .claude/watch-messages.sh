#!/bin/sh
# Waits for new messages, and ends when there are some. Claude Code wakes a session when a background command ends,
# and has no time limit for one, which the Monitor tool does. How to use it is in CLAUDE.md.
#
# sh .claude/watch-messages.sh [seconds between two looks]
cd "$(dirname "$0")/.." || exit 1
pause=${1:-60}

waiting() { sh Messages/messages.sh check 2>/dev/null | grep -oE '[0-9]{8}T[0-9]{6}Z-[^ ]+' | sort; }

# What already waits is for the check that every start of this script goes with.
seen=$(waiting)
while :; do
    sleep "$pause"

    # Brings new commits of the main branch into this checkout, when that disturbs nothing.
    sh Messages/messages.sh sync 2>&1
    now=$(waiting)
    new=$(printf '%s\n' "$now" | while read -r id; do
        [ -z "$id" ] || printf '%s\n' "$seen" | grep -qxF "$id" || echo "$id"
    done)
    if [ -n "$new" ]; then
        echo "New messages:"
        echo "$new"
        exit 0
    fi
done
