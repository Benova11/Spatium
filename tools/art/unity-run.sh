#!/usr/bin/env bash
# Run an editor method headlessly WITH graphics (no -nographics), silent (BatchModeAudioMute).
# Usage: tools/art/unity-run.sh <Namespace.Class.Method> [extra unity args]
# Log: Library/unity-run.log. Needs the editor closed on this project.
set -u
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
UNITY="/Applications/Unity/Hub/Editor/$(sed -n 's/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt")/Unity.app/Contents/MacOS/Unity"
METHOD="$1"; shift
. "$ROOT/tools/art/unity-wait.sh"; wait_for_unity || exit 2
LOG="$ROOT/Library/unity-run.log"
"$UNITY" -batchmode -quit -projectPath "$ROOT" -executeMethod "$METHOD" -logFile "$LOG" "$@"
RC=$?
grep -n "error CS[0-9]*" "$LOG" | grep "_Project" | sort -u | head -20
if [ $RC -ne 0 ]; then grep -n -B2 -A12 "Exception" "$LOG" | grep -v "^--$" | head -40; fi
echo "unity-run: $METHOD rc=$RC"
exit $RC
