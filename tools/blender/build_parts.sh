#!/usr/bin/env bash
# Generate -> bake -> export -> validate -> preview every part (or the ids given), headless.
#   tools/blender/build_parts.sh                 # all parts + family render
#   tools/blender/build_parts.sh tank_3m7_l16    # selected parts only
# Env: BLENDER (default /Applications/Blender.app/Contents/MacOS/Blender), NO_PREVIEW=1 to skip renders.
set -euo pipefail
BLENDER="${BLENDER:-/Applications/Blender.app/Contents/MacOS/Blender}"
HERE="$(cd "$(dirname "$0")" && pwd)"
LOG="${TMPDIR:-/tmp}/spatium_build_parts.log"
: > "$LOG"

run() {  # run a Blender script quietly; show its own [tag] lines, dump the log tail on failure
  local script="$1"; shift
  if ! "$BLENDER" --background --factory-startup --python-exit-code 1 --python "$HERE/$script" -- "$@" >>"$LOG" 2>&1; then
    tail -n 40 "$LOG"; echo "FAILED: $script $*"; exit 1
  fi
  grep -E '^\[|ERROR|wrote' "$LOG" | tail -n +"${SHOWN:-1}" || true
  SHOWN=$(( $(grep -cE '^\[|ERROR|wrote' "$LOG" || true) + 1 ))
}

if [ "$#" -gt 0 ]; then
  IDS=("$@"); FAMILY=0
else
  IDS=($("$BLENDER" --background --factory-startup --python-expr \
    "import sys; sys.path.insert(0, '$HERE'); import parts; print('IDS', *sorted(parts.load_all()))" 2>/dev/null \
    | awk '/^IDS/{for(i=2;i<=NF;i++) print $i}'))
  FAMILY=1
fi

for id in "${IDS[@]}"; do
  echo "== $id"
  run build_part.py --part "$id"
  run validate.py --part "$id"
  [ "${NO_PREVIEW:-0}" = 1 ] || run preview.py --part "$id"
done
if [ "$FAMILY" = 1 ] && [ "${NO_PREVIEW:-0}" != 1 ]; then
  echo "== family render"
  run preview.py --family
  echo "== family render (batch 2)"
  run preview.py --family2
fi
echo "== final validation"
run validate.py --part "${IDS[@]}"
echo "== stowed appendage envelopes"
run stow_check.py
echo "OK: ${#IDS[@]} part(s) built and validated. Log: $LOG"
