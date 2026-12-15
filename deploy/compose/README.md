# Docker Compose

Runs PostgreSQL, `anvil-runner`, `anvil-api` and the web app with one command. Only the web app has a port, bound to loopback. PostgreSQL, the runner and the API share an internal network without a route out. The API and the runner also join an `outbound` network, so the Telegram bot can reach Telegram and the runner can list your GitHub repositories. Session and checkout containers get their own network, created by the runner.

## Start

Build the agent image the runner starts sessions from:

```bash
docker build -t anvil-agent:dev agent
```

Create `.env` from the example and fill in the secrets. It is not committed.

```bash
cp deploy/compose/.env.example deploy/compose/.env
```

| Variable | Description |
| --- | --- |
| `POSTGRES_PASSWORD` | Database password, for example from `openssl rand -hex 32` |
| `ANVIL_RUNNER_KEY` | Key between the API and the runner, at least 32 characters |
| `ANVIL_IMAGE_TAG` | Tag of the published `anvil-api`, `anvil-runner` and `anvil-web` images, `main` by default |
| `ANVIL_AGENT_IMAGE` | Agent image for sessions without a toolchain |
| `ANVIL_AGENT_DOTNET_IMAGE`, `ANVIL_AGENT_NODE_IMAGE`, `ANVIL_AGENT_FULL_IMAGE` | Agent images with a toolchain, `ghcr.io/megjafari/anvil-agent-dotnet:main` and so on by default. The runner pulls one the first time a session needs it |
| `ANVIL_WEB_PORT` | Port on `127.0.0.1` for the web app |
| `ANVIL_PREVIEW_PORT` | Port on `127.0.0.1` for previews of an app running in a session, `8081` by default |
| `ANVIL_ALLOWED_USERS` | Comma-separated Tailscale logins allowed to use Anvil, such as `you@example.com`. When set, requests need one of them in `Tailscale-User-Login`, so open Anvil through `tailscale serve` |
| `CLAUDE_CODE_OAUTH_TOKEN` | Token from `claude setup-token`. Without it Claude Code asks you to log in |
| `ANVIL_GITHUB_TOKEN` | Fine-grained GitHub token with read and write access to Contents on the repositories you use, and to Pull requests for `gh` in sessions. Anvil shows a pull request's CI from its check runs, or from its GitHub Actions runs when the token may read Actions; with neither, CI shows as unknown. Needed for private repositories and for pushing |
| `ANVIL_GIT_NAME` | Name on commits made in sessions. Set it with `ANVIL_GIT_EMAIL`, or leave both empty |
| `ANVIL_GIT_EMAIL` | Email on commits made in sessions, for example your GitHub noreply address from Settings → Emails |
| `ANVIL_TELEGRAM_BOT_TOKEN` | Token from @BotFather. Leave empty to turn the bot off |
| `ANVIL_TELEGRAM_USER_ID` | Your Telegram user id. Send your bot a message, then find `"from":{"id":…}` at `https://api.telegram.org/bot<token>/getUpdates` |
| `ANVIL_TELEGRAM_NOTICE_MINUTES` | Minutes a session waits for your answer before the bot tells you |
| `ANVIL_WEB_URL` | Address you open the web app at, for links in Telegram messages |
| `ANVIL_PREVIEW_URL` | Address previews open at, such as `https://<server>.<tailnet>.ts.net:8443`. Without it Anvil does not know where to send you |

```bash
docker compose -f deploy/compose/docker-compose.yml up -d --build
```

Open http://127.0.0.1:8080, or with `ANVIL_ALLOWED_USERS` set, publish it in your tailnet and open the address it prints:

```bash
tailscale serve --bg http://127.0.0.1:8080
```

```bash
tailscale serve --bg --https=8443 http://127.0.0.1:8081
```

The second command publishes previews. Enable MagicDNS and HTTPS certificates for the tailnet first. Stop publishing with `tailscale serve --https=443 off` and `tailscale serve --https=8443 off`.

## Run on a server

The quickest way is the installer, which does every step below on a Linux server: it installs Docker and Tailscale if they are missing, keeps its files in `/opt/anvil`, writes `.env` with generated secrets and the tokens it asks for, starts the stack and publishes it with `tailscale serve`. Running it again updates Anvil and keeps `.env`.

```bash
curl -fsSL https://raw.githubusercontent.com/Megjafari/anvil/main/install.sh | sudo bash
```

To do it by hand instead:

CI publishes the images to the GitHub Container Registry for `linux/amd64` and `linux/arm64` on every push to `main`, so a server pulls them instead of building. These steps are for Debian.

Install Docker Engine from Docker's apt repository by following [Install Docker Engine on Debian](https://docs.docker.com/engine/install/debian/), then install Tailscale and join your tailnet:

```bash
curl -fsSL https://tailscale.com/install.sh | sh
```

```bash
sudo tailscale up
```

Clone the repository and create `.env`:

```bash
git clone https://github.com/Megjafari/anvil.git && cd anvil
```

```bash
cp deploy/compose/.env.example deploy/compose/.env
```

Fill it in as in the table above, with these values for a server:

- `ANVIL_AGENT_IMAGE=ghcr.io/megjafari/anvil-agent:main`
- `ANVIL_ALLOWED_USERS` set to your Tailscale login
- `ANVIL_WEB_URL` set to `https://<server>.<tailnet>.ts.net`, the address `tailscale serve` prints
- `ANVIL_PREVIEW_URL` set to the same address with `:8443`

Pull the images and start the stack. The runner does not pull the agent image itself, so pull it first:

```bash
docker pull ghcr.io/megjafari/anvil-agent:main
```

```bash
docker compose -f deploy/compose/docker-compose.yml pull
```

```bash
docker compose -f deploy/compose/docker-compose.yml up -d --no-build
```

```bash
sudo tailscale serve --bg http://127.0.0.1:8080
```

```bash
sudo tailscale serve --bg --https=8443 http://127.0.0.1:8081
```

The stack and running sessions come back by themselves after a reboot.

### Update

```bash
git pull && docker pull ghcr.io/megjafari/anvil-agent:main && docker compose -f deploy/compose/docker-compose.yml pull && docker compose -f deploy/compose/docker-compose.yml up -d --no-build
```

New sessions use the new agent image; running sessions keep theirs until they are stopped and started again.

## Stop

```bash
docker compose -f deploy/compose/docker-compose.yml down
```

Session containers and the `anvil-mirrors` volume are created by the runner, not by Compose, so they stay. Remove them when you no longer need them:

```bash
docker rm -f $(docker ps -aq --filter label=anvil.managed)
```

```bash
docker volume rm $(docker volume ls -q --filter label=anvil.managed)
```

## Known gaps

The runner runs as root to reach the Docker socket. A socket proxy that only allows the endpoints it uses replaces that later.
