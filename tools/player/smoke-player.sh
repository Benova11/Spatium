#!/usr/bin/env bash
# Run the smoke flight in the built player (S6 T7): windowed 2560x1440 on the real GPU, an isolated save root, a wall-clock limit (the player
# is killed on a hang; the player's own watchdog normally ends a stalled run first, exit code 3, with smoke.json naming the step).
# Prints pass/fail, the steps, the state hashes, the frame cost per unwarped stretch, and the machine.
# Usage: tools/player/smoke-player.sh [timeout-seconds (default 2400)] [path/to/Spatium-Smoke.app] [-batchmode: logic only, no frame cost]
# Output: Builds/macOS/smoke/ (smoke.json, screenshots, Player.log). Build first: tools/player/build-player.sh --smoke
set -u
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
LIMIT="${1:-2400}"
APP="${2:-$ROOT/Builds/macOS/Spatium-Smoke.app}"
MODE="${3:-}"
EXE="$APP/Contents/MacOS/Spatium"
[ -x "$EXE" ] || { echo "smoke-player: no player at $EXE - run tools/player/build-player.sh --smoke"; exit 2; }
OUT="$ROOT/Builds/macOS/smoke"; rm -rf "$OUT"; mkdir -p "$OUT"
LOG="$OUT/Player.log"
# The smoke flight must never read or write the player's real saves or settings: the game reads SPATIUM_SAVE_ROOT once at boot.
export SPATIUM_SAVE_ROOT="$ROOT/Library/test-saves/smoke-player"
rm -rf "$SPATIUM_SAVE_ROOT"; mkdir -p "$SPATIUM_SAVE_ROOT"
# A windowed Metal player presents no frame while the display sleeps (S6 T7: the first run never ticked). Wake it; keep it awake for the run.
caffeinate -d -u -t 5
"$EXE" -screen-fullscreen 0 -screen-width 2560 -screen-height 1440 -logFile "$LOG" -smoke flight -smokeOut "$OUT" $MODE &
PID=$!; WAITED=0
caffeinate -d -w $PID &
while kill -0 $PID 2>/dev/null; do
  if [ $WAITED -ge "$LIMIT" ]; then echo "smoke-player: timed out after ${LIMIT}s - killed"; kill $PID; sleep 5; kill -9 $PID 2>/dev/null; break; fi
  sleep 2; WAITED=$((WAITED+2))
done
wait $PID 2>/dev/null; RC=$?
grep "SMOKE: " "$LOG" | grep -v "heartbeat" | sed 's/^.*SMOKE: /SMOKE: /' | cut -c1-300
grep "SMOKE: heartbeat" "$LOG" | tail -1 | sed 's/^.*SMOKE: /last /'
EXCEPTIONS=$(grep -c "Exception" "$LOG" 2>/dev/null)
echo "smoke-player: lines naming an exception in Player.log: ${EXCEPTIONS:-0}"
[ "${EXCEPTIONS:-0}" != "0" ] && grep -m5 -A6 "Exception" "$LOG" | head -40
if [ -f "$OUT/smoke.json" ]; then
  python3 -I "$ROOT/tools/player/smoke-report.py" "$OUT/smoke.json"
else
  echo "smoke-player: no smoke.json"
  [ $RC -eq 0 ] && RC=1
fi
system_profiler SPHardwareDataType SPDisplaysDataType 2>/dev/null | grep -E "Model Name|Chip|Total Number of Cores|Memory:|Chipset Model|Metal Support|Resolution|Asleep" | sed 's/^ */hw: /'
ls "$OUT"
echo "smoke-player: rc=$RC (${WAITED}s)"
exit $RC
