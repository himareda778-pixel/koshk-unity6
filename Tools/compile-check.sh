#!/usr/bin/env bash
# Compile-check C# against the real Unity 6000.7.1f1 assemblies (no licence needed).
# usage: compile-check.sh <out.dll> <file.cs> [more.cs...]
set -u
CSC=$(ls /tmp/dotnet/sdk/*/Roslyn/bincore/csc.dll)
REF=$(ls -d /tmp/dotnet/packs/Microsoft.NETCore.App.Ref/*/ref/net8.0)
U=/tmp/unity/Editor/Data/Managed/UnityEngine
OUT="$1"; shift
ARGS=(-nologo -target:"${TARGET:-library}" -out:"$OUT" -nostdlib+ -langversion:9 -warn:1)
for f in "$REF"/*.dll; do ARGS+=(-r:"$f"); done
for f in "$U"/UnityEngine.*Module.dll; do ARGS+=(-r:"$f"); done
for f in "$U"/UnityEditor.*Module.dll; do ARGS+=(-r:"$f"); done
for f in ${EXTRA_REFS:-}; do ARGS+=(-r:"$f"); done
[ -f /tmp/unity/Editor/Data/Managed/UnityEditor.dll ] && ARGS+=(-r:/tmp/unity/Editor/Data/Managed/UnityEditor.dll)
/tmp/dotnet/dotnet "$CSC" "${ARGS[@]}" "$@" 2>&1 | grep -v 'warning CS' | head -40
