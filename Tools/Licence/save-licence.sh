#!/bin/bash
# Copy the activated licence out of the sandbox home into persistent state.
set -u
state="${1:?state dir}"
src="${HOME}/.local/share/unity3d/Unity/Unity_lic.ulf"
if [ -f "$src" ]; then
  mkdir -p "$state"; cp "$src" "$state/Unity_lic.ulf"
  echo "saved $(wc -c < "$src") bytes to $state/Unity_lic.ulf"
else
  echo "no licence file at $src"; exit 1
fi
