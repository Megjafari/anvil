#!/usr/bin/env bash
# Installs Anvil with Docker Compose on a Linux server, or updates it when run again:
#   curl -fsSL https://raw.githubusercontent.com/Megjafari/anvil/main/install.sh | sudo bash
set -euo pipefail

raw=https://raw.githubusercontent.com/Megjafari/anvil/main
dir=${ANVIL_DIR:-/opt/anvil}
agent_image=ghcr.io/megjafari/anvil-agent:main
web_port=8080
preview_port=8081

say() { printf '\n\033[1m%s\033[0m\n' "$*"; }
die() { printf 'anvil: %s\n' "$*" >&2; exit 1; }

# The script itself arrives on stdin, so questions read the terminal.
ask() {
  local answer
  read -r ${3:+-s} -p "$1${2:+ [$2]}: " answer < /dev/tty
  [ -n "${3:-}" ] && echo > /dev/tty
  answer=${answer:-${2:-}}
  case $answer in *"'"*) die "Values can not contain a single quote." ;; esac
  printf '%s' "$answer"
}

secret() { head -c 32 /dev/urandom | od -An -tx1 | tr -d ' \n'; }

[ "$(uname -s)" = Linux ] || die "Anvil installs on Linux."
[ "$(id -u)" -eq 0 ] || die "Run it as root: curl -fsSL $raw/install.sh | sudo bash"

if ! command -v docker > /dev/null; then
  say "Installing Docker"
  curl -fsSL https://get.docker.com | sh
fi

if ! command -v tailscale > /dev/null; then
  say "Installing Tailscale"
  curl -fsSL https://tailscale.com/install.sh | sh
fi

if ! tailscale status > /dev/null 2>&1; then
  say "Joining your tailnet: open the link Tailscale prints"
  tailscale up
fi

mkdir -p "$dir"
cd "$dir"
curl -fsSL "$raw/deploy/compose/docker-compose.yml" -o docker-compose.yml

if [ ! -f .env ]; then
  say "Settings (Enter skips; change them later in $dir/.env)"
  login=$(ask "Your Tailscale login, the only one allowed in (e-mail)")
  claude_token=$(ask "Claude Code token, from 'claude setup-token' on your computer" "" secret)
  github_token=$(ask "GitHub token, for private repositories and pushing" "" secret)
  git_name=$(ask "Name on commits")
  git_email=$(ask "E-mail on commits")
  umask 077
  cat > .env <<EOF
POSTGRES_PASSWORD=$(secret)
ANVIL_RUNNER_KEY=$(secret)
ANVIL_IMAGE_TAG=main
ANVIL_AGENT_IMAGE=$agent_image
ANVIL_WEB_PORT=$web_port
ANVIL_ALLOWED_USERS='$login'
CLAUDE_CODE_OAUTH_TOKEN='$claude_token'
ANVIL_GITHUB_TOKEN='$github_token'
ANVIL_GIT_NAME='$git_name'
ANVIL_GIT_EMAIL='$git_email'
ANVIL_TELEGRAM_BOT_TOKEN=
ANVIL_TELEGRAM_USER_ID=
ANVIL_TELEGRAM_NOTICE_MINUTES=5
ANVIL_WEB_URL=
ANVIL_PREVIEW_URL=
EOF
fi

# Settings added after the first install
grep -q '^ANVIL_PREVIEW_URL=' .env || echo 'ANVIL_PREVIEW_URL=' >> .env

say "Pulling and starting Anvil"
docker pull "$agent_image"
docker compose pull
docker compose up -d --no-build --remove-orphans

tailscale serve --bg "http://127.0.0.1:$web_port" > /dev/null \
  || echo "Could not publish Anvil in your tailnet. Turn on MagicDNS and HTTPS in the Tailscale admin console and run this again."
# Previews get their own port, so a page from a session can not act as Anvil.
tailscale serve --bg --https=8443 "http://127.0.0.1:$preview_port" > /dev/null \
  || echo "Could not publish previews in your tailnet."
url=$(tailscale serve status 2> /dev/null | grep -o 'https://[^ ]*' | grep -v ':8443' | head -n 1 || true)

changed=
if grep -q '^ANVIL_WEB_URL=$' .env && [ -n "$url" ]; then
  sed -i "s|^ANVIL_WEB_URL=$|ANVIL_WEB_URL=${url%/}|" .env
  changed=1
fi
if grep -q '^ANVIL_PREVIEW_URL=$' .env && [ -n "$url" ]; then
  sed -i "s|^ANVIL_PREVIEW_URL=$|ANVIL_PREVIEW_URL=${url%/}:8443|" .env
  changed=1
fi
[ -z "$changed" ] || docker compose up -d --no-build

say "Anvil runs at ${url:-the address 'tailscale serve status' shows}"
echo "Settings: $dir/.env. Run the same command again to update."
