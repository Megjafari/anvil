#!/usr/bin/env bash
set -euo pipefail

readonly activity="$1"
readonly state_directory="${HOME}/.anvil"
readonly state_file="${state_directory}/activity.json"
readonly title_file="${state_directory}/title.json"

input=$(cat)
mkdir -p "${state_directory}"

# The first message to Claude names the session, kept as a JSON string. A slash command is not a name.
if [ "${2:-}" = prompt ] && [ ! -s "${title_file}" ]; then
  printf '%s' "${input}" | node -e '
    let input = "";
    process.stdin.on("data", (chunk) => (input += chunk)).on("end", () => {
      let prompt = "";
      try { prompt = JSON.parse(input).prompt ?? ""; } catch {}
      const title = prompt.replace(/\s+/g, " ").trim().slice(0, 80);
      if (title && !title.startsWith("/")) process.stdout.write(JSON.stringify(title));
    });' > "${title_file}.tmp" 2> /dev/null || true
  if [ -s "${title_file}.tmp" ]; then mv "${title_file}.tmp" "${title_file}"; else rm -f "${title_file}.tmp"; fi
fi

title=$(cat "${title_file}" 2> /dev/null || true)
printf '{"activity":"%s","changedAt":"%s","title":%s}\n' "${activity}" "$(date -u +%Y-%m-%dT%H:%M:%SZ)" "${title:-null}" > "${state_file}.tmp"
mv "${state_file}.tmp" "${state_file}"
