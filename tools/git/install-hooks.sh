#!/usr/bin/env bash
# Chain Spatium's pre-commit checks into this clone's hooks (git hooks are not versioned).
set -euo pipefail
hook="$(git rev-parse --git-path hooks)/pre-commit"
cat > "$hook" <<'HOOK'
#!/usr/bin/env bash
exec "$(git rev-parse --show-toplevel)/tools/git/check-lfs.sh"
HOOK
chmod +x "$hook"
echo "installed $hook"
