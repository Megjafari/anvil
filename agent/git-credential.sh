#!/usr/bin/env bash
set -euo pipefail

[[ "${1:-}" == "get" && -n "${GITHUB_TOKEN:-}" ]] || exit 0

printf 'username=x-access-token\npassword=%s\n' "${GITHUB_TOKEN}"
