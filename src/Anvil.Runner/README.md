# Anvil.Runner

The only component with access to the Docker socket. It creates, lists, stops and deletes session containers, and nothing else.

## Configuration

| Setting | Environment variable | Description |
| --- | --- | --- |
| `Runner:ApiKey` | `Runner__ApiKey` | Shared key the API sends in `X-Anvil-Runner-Key`. Required, at least 32 characters |
| `SessionContainers:Image` | `SessionContainers__Image` | Agent image. `anvil-agent:dev` in Development |
| `SessionContainers:Network` | `SessionContainers__Network` | Network for session containers, created on first use with inter-container traffic off |
| `SessionContainers:MemoryBytes` | `SessionContainers__MemoryBytes` | Memory limit per session |
| `SessionContainers:Cpus` | `SessionContainers__Cpus` | CPU limit per session |
| `SessionContainers:PidsLimit` | `SessionContainers__PidsLimit` | Process limit per session |
| `SessionContainers:TmpSizeBytes` | `SessionContainers__TmpSizeBytes` | Size of the `/tmp` tmpfs |
| `SessionContainers:ClaudeCodeToken` | `SessionContainers__ClaudeCodeToken` | Passed to sessions as `CLAUDE_CODE_OAUTH_TOKEN`. Optional |

The runner refuses to start when a required setting is missing or out of range.

## API

Every `/sessions` endpoint requires the `X-Anvil-Runner-Key` header. Session ids are GUIDs.

| Method | Path | Result |
| --- | --- | --- |
| `GET` | `/healthz` | `200` |
| `GET` | `/sessions` | All sessions |
| `GET` | `/sessions/{id}` | One session, or `404` |
| `PUT` | `/sessions/{id}` | Creates the session if needed and starts it. Idempotent |
| `POST` | `/sessions/{id}/stop` | Removes the container and keeps its volumes, or `404` |
| `DELETE` | `/sessions/{id}` | Removes the container and its volumes, or `404` |

Stopping keeps the home and workspace volumes, so starting the same id again resumes the conversation.

## Run locally

```bash
docker build -t anvil-agent:dev agent
```

```bash
ASPNETCORE_ENVIRONMENT=Development Runner__ApiKey=$(openssl rand -hex 32) dotnet run --project src/Anvil.Runner
```

## Tests

```bash
dotnet test
```

Tests against the real Docker engine are skipped unless enabled. They use `anvil-agent:dev`, or the image in `ANVIL_AGENT_IMAGE`:

```bash
ANVIL_DOCKER_TESTS=1 dotnet test
```
