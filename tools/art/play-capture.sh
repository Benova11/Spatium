#!/usr/bin/env bash
# Boot the game headlessly in play mode, run a scripted scenario, write captures to Library/captures/<scenario>/.
# Scenarios are PlayCapture's (flight), AssemblyCapture's (assembly_*, entry_ui) and CompanyCapture's: company_board — the title screen, New
# company, the Board while the starting rocket is proven (frame times logged), stops, a job signed, a first flight, Continue (allow ~4 min);
# company_watch — a new company's opening flight watched from dawn on the pad to the Board, then a flight that falls short (allow ~12 min; pass 1200);
# company_desk — the design desk: a draft and its estimate, Prove with its rehearsals, the report, a proof stopped, Build (allow ~6 min; pass 900);
# company_year — the Board with its map, Jobs and the Manifest, a decline, time shown running, the news wire, then a whole year played to the
# Record (allow ~10 min; pass 1200).
# Silent (BatchModeAudioMute). Needs the editor closed. Usage: tools/art/play-capture.sh <scenario> [timeout-seconds] [extra Unity args, e.g. -captureSize 2560x1440]
set -u
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
UNITY="/Applications/Unity/Hub/Editor/$(sed -n 's/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt")/Unity.app/Contents/MacOS/Unity"
SCENARIO="${1:-orbit}"; shift || true
LIMIT=600
if [ $# -gt 0 ] && [[ "$1" =~ ^[0-9]+$ ]]; then LIMIT="$1"; shift; fi
LOG="$ROOT/Library/play-capture.log"
. "$ROOT/tools/art/unity-wait.sh"; wait_for_unity || exit 2
rm -rf "$ROOT/Library/captures/$SCENARIO"
# Headless scenarios must never read or write the player's real saves: the game reads SPATIUM_SAVE_ROOT once at boot.
export SPATIUM_SAVE_ROOT="$ROOT/Library/test-saves/capture-$SCENARIO"
rm -rf "$SPATIUM_SAVE_ROOT"; mkdir -p "$SPATIUM_SAVE_ROOT"
"$UNITY" -batchmode -projectPath "$ROOT" -executeMethod Spatium.EditorTools.Dev.PlayCapture.Run -scenario "$SCENARIO" -logFile "$LOG" "$@" &
PID=$!; WAITED=0
while kill -0 $PID 2>/dev/null; do
  if [ $WAITED -ge "$LIMIT" ]; then echo "play-capture: timed out after ${LIMIT}s"; kill $PID; sleep 5; kill -9 $PID 2>/dev/null; break; fi
  sleep 2; WAITED=$((WAITED+2))
done
wait $PID 2>/dev/null; RC=$?
grep -n "error CS[0-9]*" "$LOG" | grep "_Project" | sort -u | head -20
grep "^PlayCapture:" "$LOG" | cut -c1-260
grep -m3 -A8 "Exception: \|Exception$" "$LOG" | grep -v "^--$\|^$" | head -30
echo "play-capture: $SCENARIO rc=$RC (${WAITED}s)"; ls "$ROOT/Library/captures/$SCENARIO" 2>/dev/null
exit $RC
