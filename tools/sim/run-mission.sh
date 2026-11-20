#!/usr/bin/env bash
# Fly the LongRun missions inside Unity: the pure-mirror ascents (MissionRunTests, Lv9MissionTests) and the shipping LV-1
# and LV-9 built from their assets (Lv1AssetMissionTests, Lv9AssetMissionTests). Leaves Library/sim/run-request.json (LongRunGate lets the LongRun fixtures run only while
# it exists; the gauntlet deletes it), runs them through the unity CLI headlessly, prints the results and each mission's
# report, and removes the request. Needs the editor closed; waits for other headless Unity runs (tools/art/unity-wait.sh).
# The plain-.NET loop flies the pure missions in seconds without Unity: tools/sim/core-test.sh --filter "TestCategory=LongRun".
# Usage: tools/sim/run-mission.sh            Results: Library/sim/missions.xml, Library/sim/missions.log
# Exit:  0 = all passed · 1 = a mission failed · 2 = could not run
set -u
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
OUT="$ROOT/Library/sim"
REQUEST="$OUT/run-request.json"
XML="$OUT/missions.xml"
LOG="$OUT/missions.log"
FILTER='Spatium\.Tests\.EditMode\.Sim\.(MissionRunTests|Lv1AssetMissionTests|Lv9MissionTests|Lv9AssetMissionTests)'

command -v unity >/dev/null 2>&1 || { echo "run-mission: the 'unity' CLI is not on PATH (ADR-0007)." >&2; exit 2; }

# An editor on this project (not a sibling worktree) holds it: same rule as the gauntlet.
on_root() { awk -v r="$ROOT" '{ i = index($0, r); if (i > 0) { c = substr($0, i + length(r), 1); if (c == "" || c == " ") print } }'; }
if ps -Ao pid=,command= | grep -i "Unity.app/Contents/MacOS/Unity" | on_root | grep -q .; then
  echo "run-mission: the editor is open on this project — save, close it, re-run." >&2
  exit 2
fi

. "$ROOT/tools/art/unity-wait.sh"; wait_for_unity || exit 2
rm -f "$ROOT/Temp/UnityLockfile"

mkdir -p "$OUT"
rm -f "$XML" "$LOG"
printf '{ "requested": "%s", "filter": "%s" }\n' "$(date -u +%Y-%m-%dT%H:%M:%SZ)" "$FILTER" >"$REQUEST"
trap 'rm -f "$REQUEST"' EXIT

unity test "$ROOT" --mode EditMode --filter "$FILTER" --output "$XML" >"$LOG" 2>&1
RC=$?

if [ ! -f "$XML" ]; then
  echo "run-mission: no results (unity test exit $RC) — see $LOG" >&2
  exit 2
fi

python3 - "$XML" <<'PY'
import sys, xml.etree.ElementTree as ET
tree = ET.parse(sys.argv[1])
bad = 0
for tc in tree.iter("test-case"):
    name, result = tc.get("name"), tc.get("result")
    print(f"{result:8} {name}")
    out = tc.find("output")
    if out is not None and out.text:
        for line in out.text.splitlines():
            if line.startswith(("orbit at", "Δv expended", "sequence", "one orbit", "---")):
                print("         " + line)
    if result not in ("Passed",):
        bad += 1
        msg = tc.find("failure/message")
        if msg is not None and msg.text:
            print("         " + msg.text.strip().splitlines()[0][:200])
sys.exit(1 if bad else 0)
PY
