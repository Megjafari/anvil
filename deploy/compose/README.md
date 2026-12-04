# Docker Compose

Runs PostgreSQL, `anvil-runner`, `anvil-api` and the web app with one command. Only the web app has a port, bound to loopback. PostgreSQL, the runner and the API sit on an internal network without a route out.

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
| `ANVIL_AGENT_IMAGE` | Agent image for sessions |
| `ANVIL_WEB_PORT` | Port on `127.0.0.1` for the web app |
| `CLAUDE_CODE_OAUTH_TOKEN` | Token from `claude setup-token`. Without it Claude Code asks you to log in |

```bash
docker compose -f deploy/compose/docker-compose.yml up -d --build
```

Open http://127.0.0.1:8080.

## Stop

```bash
docker compose -f deploy/compose/docker-compose.yml down
```

Session containers are started by the runner, not by Compose, so they keep running. Remove them and their volumes when you no longer need them:

```bash
docker rm -f $(docker ps -aq --filter label=anvil.managed)
```

```bash
docker volume rm $(docker volume ls -q --filter label=anvil.managed)
```

## Known gaps

The runner runs as root to reach the Docker socket. A socket proxy that only allows the endpoints it uses replaces that later.
