#!/bin/bash
# Hold a licensing command open across turns.
#
#   Tools/Licence/hold.sh <state-dir> -- <command...>
#
# The command runs detached in its own session (setsid), so it survives the end
# of the shell that launched it and the end of the agent turn. Its output is
# copied to <state-dir>/hold.log and the last URL it printed is written to
# <state-dir>/url.txt for the agent to hand to the user.
#
# A sign-in URL dies with the process that printed it. So if the command exits
# before <state-dir>/done exists, it is restarted, url.txt is deleted first, and
# the URL it prints replaces it. Never hand out a url.txt older than the attempt
# number in attempt.txt.
set -u
state="${1:?state dir}"; shift
[ "${1:-}" = "--" ] && shift
mkdir -p "$state"

setsid nohup bash -c '
state="'"$state"'"
attempt=0
while :; do
  if [ -f "$state/done" ]; then echo "STOP done marker present" >> "$state/hold.log"; break; fi
  attempt=$((attempt+1))
  echo "=== attempt $attempt start $(date -Is)" >> "$state/hold.log"
  rm -f "$state/url.txt"
  echo "$attempt" > "$state/attempt.txt"
  out="$state/out.$attempt.log"
  "$@" > "$out" 2>&1 &
  child=$!
  echo "$child" > "$state/child.pid"
  pos=0
  while kill -0 "$child" 2>/dev/null; do
    size=$(wc -c < "$out" 2>/dev/null || echo 0)
    if [ "${size:-0}" -gt "$pos" ]; then
      tail -c +$((pos+1)) "$out" | head -c $((size-pos)) | while IFS= read -r line; do
        printf "%s %s\n" "$(date -Is)" "$line" >> "$state/hold.log"
      done
      u=$(tail -c +$((pos+1)) "$out" | head -c $((size-pos)) | grep -oE "https://[^ ]+" | tail -1)
      [ -n "${u:-}" ] && printf "%s\n" "$u" > "$state/url.txt"
      pos=$size
    fi
    sleep 1
  done
  wait "$child" 2>/dev/null
  size=$(wc -c < "$out" 2>/dev/null || echo 0)
  if [ "${size:-0}" -gt "$pos" ]; then
    tail -c +$((pos+1)) "$out" | while IFS= read -r line; do
      printf "%s %s\n" "$(date -Is)" "$line" >> "$state/hold.log"
    done
    u=$(tail -c +$((pos+1)) "$out" | grep -oE "https://[^ ]+" | tail -1)
    [ -n "${u:-}" ] && printf "%s\n" "$u" > "$state/url.txt"
  fi
  if [ -f "$state/done" ]; then echo "STOP child exited with done marker" >> "$state/hold.log"; break; fi
  echo "=== attempt $attempt ended without done marker, restarting" >> "$state/hold.log"
  sleep 2
done
' -- "$@" >> "$state/supervisor.log" 2>&1 &

sup=$!
echo "$sup" > "$state/supervisor.pid"
sleep 1
echo "supervisor $sup, state $state"
