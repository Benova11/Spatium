#!/usr/bin/env bash
# Astra (codex exec) paints one mood frame from art-source/reference/mood/prompts/<name>.txt (with _preamble.txt
# prepended) into art-source/reference/mood/<date>-<name>.png. The prompt stays beside the output (ADR-0008).
# Usage: tools/art/mood_generate.sh <name> [<name>...]   (sequential; run several copies in parallel)
set -uo pipefail
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
DIR="art-source/reference/mood"
DATE="$(date +%Y-%m-%d)"
mkdir -p "$ROOT/Library/art-logs"
for name in "$@"; do
  prompt="$ROOT/$DIR/prompts/$name.txt"
  if [ ! -f "$prompt" ]; then echo "no prompt for $name" >&2; exit 2; fi
  out="$DIR/$DATE-$name.png"
  (
    cd "$ROOT" || exit 2
    { cat "$DIR/prompts/_preamble.txt"; echo; cat "$prompt"; echo; echo "Save the image to $out"; } \
      | codex exec --skip-git-repo-check -s workspace-write
  ) >"$ROOT/Library/art-logs/mood-$name.log" 2>&1 || echo "codex exit $? for $name" >&2
  if [ -f "$ROOT/$out" ]; then echo "ok $name"; else echo "MISSING $name" >&2; fi
done
