#!/usr/bin/env bash
set -euo pipefail

readonly session_name="anvil"
readonly exit_channel="anvil-exited"
readonly workspace="/workspace"
readonly claude_state="${HOME}/.claude.json"
readonly workspace_history="${HOME}/.claude/projects/-workspace"

write_initial_claude_state() {
  [[ -f "${claude_state}" ]] && return
  cat > "${claude_state}" <<JSON
{
  "hasCompletedOnboarding": true,
  "projects": {
    "${workspace}": { "hasTrustDialogAccepted": true }
  }
}
JSON
}

has_previous_conversation() {
  compgen -G "${workspace_history}/*.jsonl" > /dev/null
}

claude_command() {
  if has_previous_conversation; then
    echo "claude --continue"
  else
    echo "claude"
  fi
}

main() {
  write_initial_claude_state
  tmux new-session -d -s "${session_name}" -c "${workspace}" \
    "$(claude_command); tmux wait-for -S ${exit_channel}"
  tmux wait-for "${exit_channel}"
}

main "$@"
