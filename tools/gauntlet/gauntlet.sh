#!/usr/bin/env bash
# Spatium build-step gauntlet — the mechanical gates (1, 2, 3, 5).
# See .claude/skills/gauntlet/SKILL.md.
#
# Runs the EditMode suite headlessly ONCE and attributes results to gates by
# fixture name. Gate 4 (unity-reviewer) and gates 6–7 are not scripted; the
# /gauntlet skill handles those.
#
# Usage:  tools/gauntlet/gauntlet.sh [--playmode] [--out <dir>]
# Exit:   0 = every mechanical gate passed (pending gates do not fail the run)
#         1 = a gate failed          2 = could not run (editor open, CLI missing)

set -u

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
OUT="$ROOT/Library/gauntlet"
PLAYMODE=0

while [ $# -gt 0 ]; do
  case "$1" in
    --playmode) PLAYMODE=1 ;;
    --out) shift; OUT="$1" ;;
    -h|--help) sed -n '2,12p' "$0"; exit 0 ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
  shift
done

if ! command -v unity >/dev/null 2>&1; then
  echo "gauntlet: the 'unity' CLI is not on PATH (ADR-0007)." >&2
  exit 2
fi

# Refuse when an editor holds this project. Two things make the obvious checks wrong:
# Temp/UnityLockfile is absent for long stretches while the editor is very much running,
# so its absence proves nothing; and lsof reports nothing for it even when it exists.
# The process list is what the unity CLI itself goes by, so go by that. Matching the
# project path literally (grep -F) keeps paths with spaces or regex characters safe.
# The project path must end there (a space or the line's end): a sibling worktree such as Spatium-feature-x
# shares the prefix, and agent worktrees live *inside* the repo (.claude/worktrees/…) — neither may count.
on_root() { awk -v r="$ROOT" '{ i = index($0, r); if (i > 0) { c = substr($0, i + length(r), 1); if (c == "" || c == " ") print } }'; }
EDITOR_PIDS="$(ps -Ao pid=,command= \
  | grep -i "Unity.app/Contents/MacOS/Unity" \
  | on_root \
  | awk '{print $1}' | tr '\n' ' ')"

if [ -n "${EDITOR_PIDS// /}" ]; then
  echo "gauntlet: the editor is open on this project (pid(s):${EDITOR_PIDS%% })." >&2
  echo "          'unity test' needs the project to itself — save, close the editor, re-run." >&2
  exit 2
fi

# Headless runs in other worktrees must finish first (see tools/art/unity-wait.sh).
. "$ROOT/tools/art/unity-wait.sh"; wait_for_unity || exit 2

# No editor process, so any lockfile left behind is definitively stale.
rm -f "$ROOT/Temp/UnityLockfile"

# Long-run filter: the headless mission runner (MissionRunTests, category LongRun) runs only when
# tools/sim/run-mission.sh has left its request file; a stale one would pull a long run into this
# suite. The gauntlet never wants it, so drop any request before the suite starts.
rm -f "$ROOT/Library/sim/run-request.json"

mkdir -p "$OUT"

# The run's own save folder: headless runs in other worktrees share Application.persistentDataPath (same company and
# product), so a suite here would read or overwrite their saves. The game reads SPATIUM_SAVE_ROOT once at boot
# (once the save service exists). It lives under this worktree's Library and is emptied at each start, so a hard kill leaves
# nothing outside the worktree and nothing stale for the next run.
export SPATIUM_SAVE_ROOT="$ROOT/Library/test-saves/gauntlet"
rm -rf "$SPATIUM_SAVE_ROOT"
mkdir -p "$SPATIUM_SAVE_ROOT"
EDIT_XML="$OUT/editmode.xml"
EDIT_LOG="$OUT/editmode.log"
PLAY_XML="$OUT/playmode.xml"
PLAY_LOG="$OUT/playmode.log"
rm -f "$EDIT_XML" "$EDIT_LOG" "$PLAY_XML" "$PLAY_LOG"

# A suite that never returns must fail, not wait forever. The first headless play-mode run sat
# for half an hour at full CPU with nothing in the log: the game had booted inside the runner's
# play session and loaded its first scene over the runner's own, so nothing was left to report.
# Seconds per suite; play-mode drives real physics in real time, so it is the slower of the two.
SUITE_TIMEOUT="${GAUNTLET_SUITE_TIMEOUT:-900}"

# Unity's play-mode runner writes Assets/InitTestScene<guid>.unity and removes it when the run
# ends. A run that was killed leaves it behind and the next run imports a stale scene. No editor
# holds the project at this point, so any that exist are orphans.
clean_runner_leftovers() {
  rm -f "$ROOT"/Assets/InitTestScene*.unity "$ROOT"/Assets/InitTestScene*.unity.meta
}

# The CLI launches the editor as a separate process; killing the CLI alone leaves the editor
# spinning. Match the headless test editor for this project only (-runTests), never a GUI editor.
kill_test_editor() {
  local sig="$1"
  ps -Ao pid=,command= \
    | grep -i "Unity.app/Contents/MacOS/Unity" \
    | grep -F -- "-runTests" \
    | on_root \
    | awk '{print $1}' | xargs -n1 kill "$sig" 2>/dev/null
}

# run_suite <mode> <xml> <log>  → the CLI's exit code, or 124 when the deadline killed it.
run_suite() {
  local mode="$1" xml="$2" log="$3" cli waited=0
  clean_runner_leftovers
  unity test "$ROOT" --mode "$mode" --output "$xml" >"$log" 2>&1 &
  cli=$!
  while kill -0 "$cli" 2>/dev/null; do
    if [ "$waited" -ge "$SUITE_TIMEOUT" ]; then
      echo "gauntlet: $mode suite exceeded ${SUITE_TIMEOUT}s — killing it." >&2
      kill "$cli" 2>/dev/null
      kill_test_editor -TERM
      sleep 10
      kill_test_editor -KILL
      wait "$cli" 2>/dev/null
      clean_runner_leftovers
      return 124
    fi
    sleep 5
    waited=$((waited + 5))
  done
  wait "$cli"
}

echo "gauntlet: running EditMode suite headlessly (this takes a minute or two)…"
run_suite EditMode "$EDIT_XML" "$EDIT_LOG"
EDIT_RC=$?

PLAY_RC=""
if [ "$PLAYMODE" -eq 1 ]; then
  echo "gauntlet: running PlayMode suite…"
  run_suite PlayMode "$PLAY_XML" "$PLAY_LOG"
  PLAY_RC=$?
fi

# Gate 1's other half (S6 fix-batch gate-4 S2): the smoke player's scripts. The editor never compiles the SPATIUM_SMOKE code
# (Spatium.Diagnostics, the smoke installer blocks), so the EditMode run above cannot see an error in it. PlayerBuild -smoke
# -scriptsOnly compiles the player scripts with the smoke define and checks the assembly list; build-player.sh waits for the shared
# Unity slot itself (tools/art/unity-wait.sh) and runs after the suites' editor has quit. Its log: Library/build-player-smoke.log.
echo "gauntlet: compiling the smoke player's scripts…"
SMOKE_OUT="$("$ROOT/tools/player/build-player.sh" --smoke --scripts-only 2>&1)"
SMOKE_RC=$?
printf '%s\n' "$SMOKE_OUT" > "$OUT/smoke-scripts.log"

# Gate 7's mechanical half: the context docs must stay inside their budget. Cheap, needs no
# editor, and catches the failure mode that let PROJECT-STATUS.md reach 93 KB unnoticed.
DOC_BUDGET_OUT="$("$ROOT/tools/docs/check-doc-budget.sh" --quiet 2>&1)"
DOC_BUDGET_RC=$?

python3 - "$ROOT" "$EDIT_XML" "$EDIT_LOG" "$EDIT_RC" "$PLAY_XML" "${PLAY_RC:-none}" <<'PY' "$DOC_BUDGET_RC" "$DOC_BUDGET_OUT" "$SMOKE_RC" "$SMOKE_OUT"
import os, re, sys, glob
import xml.etree.ElementTree as ET

root, edit_xml, edit_log, edit_rc, play_xml, play_rc = sys.argv[1:7]
doc_budget_rc, doc_budget_out = int(sys.argv[7]), sys.argv[8]
smoke_rc, smoke_out = int(sys.argv[9]), sys.argv[10]
edit_rc = int(edit_rc)

PASS, FAIL, PEND = "✅", "❌", "⬜"
rows = []      # (gate, label, status, detail)
failed = False

# ---- Gate 1: compiles clean --------------------------------------------------
# The CLI's own log may be sparse; the editor log is the authority for CS errors.
def compile_errors():
    errs = set()
    # The project's own Logs/Editor.log is where a CLI-launched editor writes, NOT the
    # per-user log under ~/Library. Reading only the latter is why an early run reported
    # "no results file" instead of naming the one compiler error that caused it.
    candidates = [edit_log, os.path.join(root, "Logs", "Editor.log")]
    candidates = [c for c in candidates if os.path.exists(c)]
    if not candidates:
        # The per-user log is shared by every worktree's editor: a stale error from another checkout
        # must not fail this one, so it is read only when this run left no log of its own.
        shared = os.path.expanduser("~/Library/Logs/Unity/Editor.log")
        candidates = [shared] if os.path.exists(shared) else []
    for path in candidates:
        try:
            with open(path, errors="replace") as f:
                for line in f:
                    m = re.search(r"error CS\d{4}", line)
                    if m and "_Project" in line:
                        errs.add(line.strip())
        except OSError:
            pass
    return sorted(errs)

# The smoke player's scripts (build-player.sh --smoke --scripts-only): a failure fails the gate whatever the editor's compile says.
smoke_errs = sorted(set(l.strip() for l in smoke_out.splitlines() if re.search(r"error CS\d{4}", l)))
smoke_unrun = smoke_rc == 2   # build-player.sh exits 2 when the Unity slot stayed busy: the compile did not run, which is not a failure
if smoke_rc == 0 or smoke_unrun:
    smoke_note = ""
else:
    failed = True
    smoke_note = "; smoke player scripts FAILED: " + (" ‖ ".join(e[:150] for e in smoke_errs[:3]) if smoke_errs
        else f"build-player.sh --smoke --scripts-only exit {smoke_rc} (Library/build-player-smoke.log)")

errs = compile_errors()
if errs:
    failed = True
    shown = " ‖ ".join(e[:150] for e in errs[:3])
    rows.append((1, "Compiles clean", FAIL, f"{len(errs)} C# error(s): {shown}{smoke_note}"))
elif not os.path.exists(edit_xml):
    failed = True
    tail = ""
    try:
        with open(edit_log, errors="replace") as f:
            tail = "".join(f.readlines()[-5:]).strip().replace("\n", " | ")
    except OSError:
        pass
    why = "timed out and was killed" if edit_rc == 124 else f"unity test exit {edit_rc}"
    rows.append((1, "Compiles clean", FAIL, f"no results file ({why}). Log tail: {tail[:200]}{smoke_note}"))
elif smoke_note:
    rows.append((1, "Compiles clean", FAIL, f"0 C# errors in _Project in the editor{smoke_note}"))
elif smoke_unrun:
    rows.append((1, "Compiles clean", PEND, "0 C# errors in _Project in the editor; smoke player scripts COULD NOT RUN (Unity slot busy, build-player.sh exit 2) - rerun"))
else:
    rows.append((1, "Compiles clean", PASS, "0 C# errors in _Project, incl. smoke player scripts"))

# ---- Parse NUnit results -----------------------------------------------------
def cases(path):
    if not os.path.exists(path):
        return []
    tree = ET.parse(path)
    out = []
    for tc in tree.iter("test-case"):
        name = tc.get("fullname") or tc.get("name") or ""
        result = tc.get("result") or ""
        msg = ""
        f = tc.find("failure/message")
        if f is not None and f.text:
            msg = f.text.strip().splitlines()[0][:160]
        out.append((name, result, msg))
    return out

edit_cases = cases(edit_xml)

def gate(match, gate, label):
    global failed
    sel = [c for c in edit_cases if match(c[0])]
    if not sel:
        rows.append((gate, label, PEND, "no fixtures yet"))
        return
    bad = [c for c in sel if c[1] not in ("Passed", "Skipped")]
    if bad:
        failed = True
        rows.append((gate, label, FAIL, f"{len(bad)}/{len(sel)} failed — {bad[0][0].split('.')[-1]}: {bad[0][2]}"))
    else:
        rows.append((gate, label, PASS, f"{len(sel)}/{len(sel)}"))

OURS = "Spatium.Tests.EditMode."
GUARDS = "Spatium.Tests.EditMode.Guards."
LONGRUN = "Spatium.Tests.EditMode.Sim.MissionRunTests."   # the mission-runner fixture (tools/sim); run by run-mission.sh, not here

if os.path.exists(edit_xml):
    gate(lambda n: "ArchitectureGuardTests" in n, 2, "Architecture guards")
    # Everything of ours that is not a guard or the long-run fixture (its helpers' unit tests do count).
    # Deliberately not just Core.*: a Services or UI
    # fixture left out of the matcher would fail without failing any gate.
    # Guards that have their own gate (2, 5) are excluded; every other guard fixture (performance,
    # save shape, ...) counts here, so a failing guard can never pass the gauntlet unnoticed.
    gate(lambda n: n.startswith(OURS) and not n.startswith(LONGRUN)
         and "ArchitectureGuardTests" not in n and "SimulationGuardTests" not in n, 3, "Unit tests")
    gate(lambda n: "SimulationGuardTests" in n, 5, "Simulation guards")
else:
    for g, l in ((2, "Architecture guards"), (3, "Unit tests"), (5, "Simulation guards")):
        rows.append((g, l, PEND, "not run — no results"))

rows.append((4, "unity-reviewer pass", "🤖", "run by the /gauntlet skill on the step's diff"))

def playmode_fixtures_on_disk():
    for path in glob.glob(os.path.join(root, "Assets", "_Project", "Tests", "PlayMode", "**", "*.cs"), recursive=True):
        try:
            with open(path, errors="replace") as f:
                text = f.read()
                if "[UnityTest]" in text or "[Test]" in text:
                    return True
        except OSError:
            pass
    return False

if play_rc != "none":
    play_cases = cases(play_xml)
    bad = [c for c in play_cases if c[1] not in ("Passed", "Skipped")]
    if not os.path.exists(play_xml):
        # A run that produced nothing is a failure, never "pending" — the first version of this
        # script printed "no fixtures yet" here and PASSED, over a run that had hung for 27 minutes.
        failed = True
        why = "timed out and was killed" if play_rc == "124" else f"unity test exit {play_rc}"
        rows.append(("P", "PlayMode suite", FAIL,
                     f"no results file — {why}. A run that never reports usually means something loaded a scene over the runner's"))
    elif not play_cases and playmode_fixtures_on_disk():
        failed = True
        rows.append(("P", "PlayMode suite", FAIL, "fixtures exist on disk but none ran"))
    elif not play_cases:
        rows.append(("P", "PlayMode suite", PEND, "no fixtures yet"))
    elif bad:
        failed = True
        rows.append(("P", "PlayMode suite", FAIL, f"{len(bad)}/{len(play_cases)} failed — {bad[0][0].split('.')[-1]}: {bad[0][2]}"))
    else:
        rows.append(("P", "PlayMode suite", PASS, f"{len(play_cases)}/{len(play_cases)}"))

rows.append((6, "Feel verdict", "🧑", "Ben's — against the step's named checks in the plan"))
if doc_budget_rc == 0:
    rows.append((7, "Status doc updated", "📝",
                 "docs within budget ✅ — still needs a dated Activity Log entry + task table row"))
else:
    failed = True
    over = "; ".join(l.split()[1] for l in doc_budget_out.splitlines() if l.startswith("OVER"))
    rows.append((7, "Status doc updated", FAIL,
                 f"doc budget exceeded: {over} — trim to docs/archive/, don't raise the ceiling"))

rows.sort(key=lambda r: (str(r[0]) if r[0] != "P" else "3.5"))
print()
print("| # | Gate | Result | Detail |")
print("|---|------|--------|--------|")
for g, l, s, d in rows:
    print(f"| {g} | {l} | {s} | {d} |")
print()
print(f"results: {edit_xml}" + (f", {play_xml}" if play_rc != "none" else ""))
print("MECHANICAL GATES: " + ("FAILED" if failed else "COULD NOT RUN (the smoke compile; see gate 1)" if smoke_unrun else "PASSED (pending gates are not failures)"))
sys.exit(1 if failed else (2 if smoke_unrun else 0))
PY
