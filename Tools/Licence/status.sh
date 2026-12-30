#!/bin/bash
# What the licence holder is doing right now.
set -u
state="${1:?state dir}"
sup=$(cat "$state/supervisor.pid" 2>/dev/null || echo 0)
child=$(cat "$state/child.pid" 2>/dev/null || echo 0)
printf "supervisor %s: %s\n" "$sup" "$(kill -0 "$sup" 2>/dev/null && echo alive || echo DEAD)"
printf "child %s: %s\n" "$child" "$(kill -0 "$child" 2>/dev/null && echo alive || echo DEAD)"
printf "attempt: %s\n" "$(cat "$state/attempt.txt" 2>/dev/null || echo 0)"
printf "url: %s\n" "$(cat "$state/url.txt" 2>/dev/null || echo none)"
printf "done marker: %s\n" "$([ -f "$state/done" ] && echo present || echo absent)"
printf "log tail:\n"; tail -4 "$state/hold.log" 2>/dev/null
