#!/usr/bin/env bash
set -euo pipefail

readonly clone_url="$1"
readonly mirror="/mirrors/$2"
readonly branch="$3"
readonly workspace="/workspace"

export GIT_TERMINAL_PROMPT=0

fail() {
  echo "$1" >&2
  exit 1
}

refresh_mirror() {
  if [[ ! -d "${mirror}" ]]; then
    git init --quiet --bare "${mirror}" || return 1
    git -C "${mirror}" remote add origin "${clone_url}" || return 1
    git -C "${mirror}" config remote.origin.fetch "+refs/heads/*:refs/heads/*" || return 1
  fi

  git -C "${mirror}" remote set-url origin "${clone_url}" || return 1
  git -C "${mirror}" fetch --quiet --prune --tags origin || return 1
  point_head_at_default_branch
}

point_head_at_default_branch() {
  local default_ref
  default_ref="$(git -C "${mirror}" ls-remote --symref origin HEAD | awk '/^ref:/ { print $2; exit }')" || return 1
  [[ -z "${default_ref}" ]] || git -C "${mirror}" symbolic-ref HEAD "${default_ref}"
}

clone_workspace() {
  git clone --quiet "${mirror}" "${workspace}" || return 1
  git -C "${workspace}" remote set-url origin "${clone_url}" || return 1
  git -C "${workspace}" switch --quiet --create "${branch}"
}

empty_workspace() {
  find "${workspace}" -mindepth 1 -delete
}

main() {
  if [[ -e "${workspace}/.git" ]]; then
    echo "The workspace is already checked out."
    return
  fi

  refresh_mirror \
    || fail "Could not fetch ${clone_url}. Check that the repository exists and that the GitHub token can read it."

  if ! clone_workspace; then
    empty_workspace
    fail "Could not check out ${branch} from ${clone_url}."
  fi

  echo "Checked out ${branch} from ${clone_url}."
}

main "$@"
