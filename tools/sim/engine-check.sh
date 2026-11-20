#!/usr/bin/env bash
# Compile-check the engine-side code (Assets/_Project/Code, all assemblies merged) without Unity, in seconds.
# Works in a worktree: it borrows the package assemblies Unity built in the MAIN checkout's Library.
# It checks syntax and types only — asmdef boundaries and the real build are Unity's (gauntlet gates 1–2).
# Usage: tools/sim/engine-check.sh
set -u
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
MAIN="$(git -C "$ROOT" worktree list --porcelain | sed -n '1s/^worktree //p')"
VERSION="$(sed -n 's/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt")"
if [ ! -d "$MAIN/Library/ScriptAssemblies" ]; then echo "engine-check: $MAIN/Library/ScriptAssemblies missing — open or import the main checkout once." >&2; exit 2; fi
OUT="$ROOT/Library/engine-check"; [ "$ROOT" != "$MAIN" ] && OUT="$MAIN/Library/engine-check-$(basename "$ROOT")"
dotnet build "$ROOT/tools/sim/engine-check/EngineCheck.csproj" --nologo -v q -clp:NoSummary \
  -p:MainLibrary="$MAIN/Library/" -p:UnityVersion="$VERSION" -p:WithEditor=true \
  -p:BaseOutputPath="$OUT/bin/" -p:BaseIntermediateOutputPath="$OUT/obj/" 2>&1 | grep -E "error|Build succeeded" | sed "s|$ROOT/||g" | sort -u | head -40
exit ${PIPESTATUS[0]}
