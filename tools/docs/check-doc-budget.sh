#!/usr/bin/env bash
# Spatium context-doc budget guard.
#
# Docs cost context: PROJECT-STATUS.md and CLAUDE.md are read at the start of every
# session, and the specs/plans/ADRs are read on demand per task. Left alone, they grow
# — PROJECT-STATUS.md reached 93 KB (~23k tokens) before a split on Riser, two
# thirds of it a narrative activity log that git already recorded.
#
# The budgets below are the source of truth; no doc restates them.
# Anything under docs/archive/ is exempt by design: it is never read unless asked for.
#
# Usage:  tools/docs/check-doc-budget.sh [--quiet]
# Exit:   0 = every doc within budget   1 = at least one over

set -u

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
QUIET=0
[ "${1:-}" = "--quiet" ] && QUIET=1

# Budgets in bytes. Warn at 80% so a doc is trimmed before it fails a build step.
BUDGET_STATUS=$((24 * 1024))   # read every session; sized for the live state plus the in-flight step
BUDGET_CLAUDE=$((8 * 1024))    # always in context
BUDGET_LONGFORM=$((48 * 1024)) # specs, plans, architecture — read on demand
BUDGET_ADR=$((12 * 1024))      # one decision, one record

fail=0
warn=0

check() {
  local path="$1" budget="$2" label="$3"
  [ -f "$ROOT/$path" ] || return 0
  local size pct
  size=$(wc -c < "$ROOT/$path" | tr -d ' ')
  pct=$(( size * 100 / budget ))
  if [ "$size" -gt "$budget" ]; then
    printf 'OVER   %-58s %6s KB / %s KB budget (%s%%)  [%s]\n' \
      "$path" "$((size / 1024))" "$((budget / 1024))" "$pct" "$label"
    fail=1
  elif [ "$pct" -ge 80 ]; then
    [ "$QUIET" -eq 1 ] || printf 'near   %-58s %6s KB / %s KB budget (%s%%)\n' \
      "$path" "$((size / 1024))" "$((budget / 1024))" "$pct"
    warn=1
  else
    [ "$QUIET" -eq 1 ] || printf 'ok     %-58s %6s KB / %s KB budget (%s%%)\n' \
      "$path" "$((size / 1024))" "$((budget / 1024))" "$pct"
  fi
}

[ "$QUIET" -eq 1 ] || echo "Doc budget (docs/archive/ is exempt):"

check "docs/PROJECT-STATUS.md" "$BUDGET_STATUS" "read every session"
check "CLAUDE.md"              "$BUDGET_CLAUDE" "always in context"

# Long-form docs read on demand. -print0/read -d keeps paths with spaces intact.
while IFS= read -r -d '' f; do
  check "${f#"$ROOT"/}" "$BUDGET_LONGFORM" "read on demand"
done < <(find "$ROOT/docs/specs" "$ROOT/docs/plans" "$ROOT/docs/architecture" "$ROOT/docs/ux" \
           -name '*.md' -type f -print0 2>/dev/null | sort -z)

while IFS= read -r -d '' f; do
  check "${f#"$ROOT"/}" "$BUDGET_ADR" "one ADR"
done < <(find "$ROOT/docs/adr" -name '*.md' -type f -print0 2>/dev/null | sort -z)

echo
if [ "$fail" -eq 1 ]; then
  cat >&2 <<'MSG'
Doc budget exceeded. Trim, don't raise the ceiling:
  - PROJECT-STATUS.md carries only what is CURRENTLY true. Completed work and old
    activity entries move to docs/archive/.
  - Rationale belongs in an ADR, not in the status doc or a spec.
  - Don't restate CLAUDE.md or an ADR; link to it. Both already load automatically.
  - A spec that outgrew its budget usually wants splitting by topic, not compressing.
MSG
  exit 1
fi

[ "$warn" -eq 1 ] && echo "All within budget (some near the ceiling — trim on the next edit)." \
                  || echo "All within budget."
exit 0
