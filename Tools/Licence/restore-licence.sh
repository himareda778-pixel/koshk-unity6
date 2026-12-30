#!/bin/bash
# Put a saved Unity Personal licence file back where the editor looks for it.
# The sandbox home is wiped on a restart; the copy in <state-dir> is not.
set -u
state="${1:?state dir}"
dest="${HOME}/.local/share/unity3d/Unity"
if [ -f "$state/Unity_lic.ulf" ]; then
  mkdir -p "$dest"
  cp "$state/Unity_lic.ulf" "$dest/Unity_lic.ulf"
  echo "restored licence to $dest/Unity_lic.ulf ($(wc -c < "$state/Unity_lic.ulf") bytes)"
else
  echo "no saved licence in $state"
fi
