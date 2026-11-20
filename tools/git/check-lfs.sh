#!/usr/bin/env bash
# Refuse a commit that stages a binary file over 100 KB outside Git LFS.
# Large text (Unity YAML scenes, prefabs, terrain assets) stays in git for Smart Merge.
# Fix a hit by adding its extension to .gitattributes, then: git add --renormalize <path>
# Installed as .git/hooks/pre-commit by tools/git/install-hooks.sh.
set -euo pipefail
limit=$((100 * 1024))
bad=0
while IFS=$'\t' read -r added deleted path; do
  [ "$added" = "-" ] || continue                       # numstat marks binary files with "-".
  [ "$(git check-attr filter -- "$path" | awk '{print $NF}')" = "lfs" ] && continue
  size=$(git cat-file -s ":$path" 2>/dev/null || echo 0)
  if [ "$size" -gt "$limit" ]; then
    echo "check-lfs: $path is a $((size / 1024)) KB binary outside LFS" >&2; bad=1
  fi
done < <(git diff --cached --numstat --diff-filter=AM)
[ "$bad" -eq 0 ] || { echo "check-lfs: add the extension to .gitattributes and git add --renormalize the file." >&2; exit 1; }
