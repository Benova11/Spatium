#!/usr/bin/env bash
# Build the macOS player headlessly (S6 T7): the Addressables content, then a Standalone IL2CPP player for Apple silicon, through
# Spatium.EditorTools.Build.PlayerBuild.Run. Needs the editor closed; waits for the machine-wide headless Unity slot.
# Usage: tools/player/build-player.sh [--smoke] [--development] [--scripts-only]
#   --smoke        the smoke variant (SPATIUM_SMOKE: the Spatium.Diagnostics assembly) -> Builds/macOS/Spatium-Smoke.app
#   --development  a development player
#   --scripts-only compile the player scripts (with the variant's defines) and check the assembly list, then stop
# Default output: Builds/macOS/Spatium.app (git-ignored). Log: Library/build-player[-smoke].log. Non-zero exit on any build error, and when
# the shipping build contains the Diagnostics assembly (or the smoke build lacks it).
set -u
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
UNITY="/Applications/Unity/Hub/Editor/$(sed -n 's/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt")/Unity.app/Contents/MacOS/Unity"
ARGS=(); SMOKE=0
for a in "$@"; do
  case "$a" in
    --smoke) ARGS+=(-smoke); SMOKE=1 ;;
    --development) ARGS+=(-development) ;;
    --scripts-only) ARGS+=(-scriptsOnly) ;;
    *) echo "usage: $0 [--smoke] [--development] [--scripts-only]" >&2; exit 64 ;;
  esac
done
if [ $SMOKE -eq 1 ]; then APP="$ROOT/Builds/macOS/Spatium-Smoke.app"; LOG="$ROOT/Library/build-player-smoke.log"
else APP="$ROOT/Builds/macOS/Spatium.app"; LOG="$ROOT/Library/build-player.log"; fi
. "$ROOT/tools/art/unity-wait.sh"; wait_for_unity || exit 2
STARTED=$(date +%s)
"$UNITY" -batchmode -quit -projectPath "$ROOT" -buildTarget OSXUniversal -executeMethod Spatium.EditorTools.Build.PlayerBuild.Run \
  -buildOut "$APP" -logFile "$LOG" ${ARGS[@]+"${ARGS[@]}"}
RC=$?
grep -n "error CS[0-9]*" "$LOG" | sort -u | head -20
grep "PlayerBuild: " "$LOG" | sed 's/^.*PlayerBuild: /PlayerBuild: /' | cut -c1-400
if [ $RC -ne 0 ]; then grep -n -B2 -A12 "Exception\|Build Failed\|Error building" "$LOG" | grep -v "^--$" | head -40; fi
# Which of our assemblies the player carries (IL2CPP: the list the runtime loads).
LIST="$APP/Contents/Resources/Data/ScriptingAssemblies.json"
if [ $RC -eq 0 ] && [ -f "$LIST" ]; then
  echo "build-player: Spatium assemblies: $(grep -o '"Spatium\.[A-Za-z.]*\.dll"' "$LIST" | tr -d '"' | sort -u | tr '\n' ' ')"
  if grep -q '"Spatium.Diagnostics.dll"' "$LIST"; then HAS=1; else HAS=0; fi
  if [ $SMOKE -ne $HAS ]; then echo "build-player: FAIL - Spatium.Diagnostics present=$HAS in a smoke=$SMOKE build"; RC=1; fi
fi
[ -d "$APP" ] && echo "build-player: $(du -sh "$APP" | cut -f1) $APP"
echo "build-player: rc=$RC ($(( $(date +%s) - STARTED ))s)"
exit $RC
