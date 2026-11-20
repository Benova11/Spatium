#!/usr/bin/env bash
# Source this, then call wait_for_unity. Headless Unity runs must not overlap, even across worktrees: a second
# batch-mode editor kills the first one's IL post-processing runner and one of them crashes. Waits (up to 40 min)
# until no other batch-mode Unity is running on this machine.
wait_for_unity() {
  local waited=0
  while pgrep -f "Unity.app/Contents/MacOS/Unity -batchmode" >/dev/null 2>&1; do
    [ $waited -eq 0 ] && echo "unity-wait: another headless Unity is running; waiting…" >&2
    sleep 5; waited=$((waited + 5))
    if [ $waited -ge 2400 ]; then echo "unity-wait: gave up after 40 min" >&2; return 1; fi
  done
  return 0
}
