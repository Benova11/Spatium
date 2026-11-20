#!/usr/bin/env bash
# Register the Meshy MCP server, with its API key, for every Unity project at local scope.
# Run in your own terminal (NOT inside Claude Code): the key is read hidden and never printed.
# Art pipeline spec §6 (docs/specs/2026-11-20-art-asset-pipeline.md).
set -euo pipefail

REPOS=("$HOME/Unity/Spatium" "$HOME/Unity/Pond" "$HOME/Unity/Riser")

printf 'Paste the Meshy API key (hidden), then Enter: '
IFS= read -rs KEY; echo
case "$KEY" in msy_*) ;; *) echo "That doesn't look like a Meshy key (expected msy_…)." >&2; exit 1 ;; esac

ENTRY="$(KEY="$KEY" python3 -c 'import json,os; print(json.dumps({"command":"npx","args":["-y","@meshy-ai/meshy-mcp-server"],"env":{"MESHY_API_KEY":os.environ["KEY"]}}))')"
unset KEY

for repo in "${REPOS[@]}"; do
  [ -d "$repo" ] || continue
  ( cd "$repo"
    claude mcp remove meshy -s local >/dev/null 2>&1 || true
    claude mcp add-json meshy "$ENTRY" -s local >/dev/null )
done
unset ENTRY

# Verify the shape only — never the value.
python3 - "${REPOS[@]}" <<'PY'
import json, os, sys
d = json.load(open(os.path.expanduser('~/.claude.json')))['projects']
for p in sys.argv[1:]:
    e = d.get(p, {}).get('mcpServers', {}).get('meshy', {})
    env = e.get('env', {})
    ok = list(env) == ['MESHY_API_KEY'] and env['MESHY_API_KEY'].startswith('msy_')
    print(f"{os.path.basename(p)}: {'OK' if ok else 'BROKEN'} (key length {len(env.get('MESHY_API_KEY', ''))})")
PY
echo "Now in Claude Code: /mcp → reconnect meshy (or restart the session)."
