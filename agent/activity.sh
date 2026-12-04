#!/usr/bin/env bash
set -euo pipefail

readonly activity="$1"
readonly state_directory="${HOME}/.anvil"
readonly state_file="${state_directory}/activity.json"

cat > /dev/null
mkdir -p "${state_directory}"
printf '{"activity":"%s","changedAt":"%s"}\n' "${activity}" "$(date -u +%Y-%m-%dT%H:%M:%SZ)" > "${state_file}.tmp"
mv "${state_file}.tmp" "${state_file}"
