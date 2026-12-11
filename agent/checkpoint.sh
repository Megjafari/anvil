#!/usr/bin/env bash
# Checkpoints of the session's workspace: its files, untracked ones included and ignored ones not, and what is staged.
# Each is a commit under refs/anvil/checkpoints, which nothing pushes, made without touching the files, the staging area
# or HEAD. Restoring brings back the files and the staging area and leaves HEAD and the commits alone.
#
#   anvil-checkpoint create <label>   prints the checkpoint's id
#   anvil-checkpoint prompt           creates one named after the prompt a Claude Code hook passes on stdin
#   anvil-checkpoint list             prints "<id>\t<label>" per checkpoint, newest first
#   anvil-checkpoint changes <id>     prints the number of commits made since on a line, then "<status>\0<path>\0" per
#                                     file restoring changes
#   anvil-checkpoint restore <id>     saves the current state as a checkpoint first, so a restore can be undone
set -euo pipefail

readonly prefix=refs/anvil/checkpoints
readonly keep=50

cd "${ANVIL_WORKSPACE:-/workspace}"
export GIT_AUTHOR_NAME=Anvil GIT_AUTHOR_EMAIL=anvil@localhost GIT_COMMITTER_NAME=Anvil GIT_COMMITTER_EMAIL=anvil@localhost

# A copy of the staging area, so neither git nor Claude ever waits for a lock this script holds.
with_index_copy() {
  local index
  index=$(mktemp -u)
  cp "$(git rev-parse --git-path index)" "$index" 2> /dev/null || true
  GIT_INDEX_FILE=$index "$@"
  rm -f "$index"
}

files_tree() { git add -A > /dev/null 2>&1 && git write-tree; }

find_checkpoint() {
  case $1 in *[!0-9]* | '') return 1 ;; esac
  git rev-parse --verify -q "$prefix/$1^{commit}"
}

create() {
  local head files staged latest name staged_commit checkpoint
  head=$(git rev-parse --verify -q HEAD) || return 0
  files=$(with_index_copy files_tree)
  staged=$(with_index_copy git write-tree)
  latest=$(git for-each-ref --count=1 --sort=-refname --format='%(refname:lstrip=3)' "$prefix")
  if [ -n "$latest" ] \
    && [ "$(git rev-parse "$prefix/$latest^{tree}" "$prefix/$latest^1" "$prefix/$latest^2^{tree}")" = "$(printf '%s\n' "$files" "$head" "$staged")" ]; then
    echo "$latest"
    return 0
  fi

  staged_commit=$(git commit-tree "$staged" -p "$head" -m "Staged")
  checkpoint=$(git commit-tree "$files" -p "$head" -p "$staged_commit" -m "$1")
  name=$(date +%s%3N)
  case $name in *N) name=$(date +%s)000 ;; esac # without GNU date
  # Always after the last one, so the list keeps its order even if the clock steps back.
  if [ -n "$latest" ] && [ "$name" -le "$latest" ]; then name=$((latest + 1)); fi
  git update-ref "$prefix/$name" "$checkpoint"
  git for-each-ref --sort=-refname --format='%(refname)' "$prefix" | tail -n +$((keep + 1)) \
    | while read -r old; do git update-ref -d "$old"; done
  echo "$name"
}

case ${1:-} in
  create)
    create "${2:?A label is required.}"
    ;;
  prompt)
    label=$(node -e '
      let input = "";
      process.stdin.on("data", (chunk) => (input += chunk)).on("end", () => {
        let prompt = "";
        try { prompt = JSON.parse(input).prompt ?? ""; } catch {}
        process.stdout.write(prompt.replace(/\s+/g, " ").trim().slice(0, 80));
      });')
    create "Before: ${label:-your message}" > /dev/null
    ;;
  list)
    git for-each-ref --sort=-refname --format='%(refname:lstrip=3)%09%(subject)' "$prefix"
    ;;
  changes)
    checkpoint=$(find_checkpoint "${2:-}") || { echo missing; exit 0; }
    git rev-list --count "$checkpoint^1..HEAD"
    git diff -z --no-renames --name-status "$(with_index_copy files_tree)" "$checkpoint^{tree}"
    ;;
  restore)
    checkpoint=$(find_checkpoint "${2:-}") || { echo missing; exit 0; }
    create "Before restoring" > /dev/null
    # Staging everything first lets read-tree remove the files that came after the checkpoint.
    git add -A
    git read-tree -u --reset "$checkpoint^{tree}"
    git read-tree "$checkpoint^2^{tree}"
    git update-index -q --refresh > /dev/null || true
    echo restored
    ;;
  *)
    echo "Usage: anvil-checkpoint create <label> | prompt | list | changes <id> | restore <id>" >&2
    exit 2
    ;;
esac
