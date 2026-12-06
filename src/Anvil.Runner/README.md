# Anvil.Runner

The only component with access to the Docker socket. It creates, lists, stops and deletes session containers, and attaches terminals to them.

## Configuration

| Setting | Environment variable | Description |
| --- | --- | --- |
| `Runner:ApiKey` | `Runner__ApiKey` | Shared key the API sends in `X-Anvil-Runner-Key`. Required, at least 32 characters |
| `SessionContainers:Image` | `SessionContainers__Image` | Agent image. `anvil-agent:dev` in Development |
| `SessionContainers:Network` | `SessionContainers__Network` | Network for session containers, created on first use with inter-container traffic off |
| `SessionContainers:MirrorVolume` | `SessionContainers__MirrorVolume` | Volume that holds a mirror of every repository, `anvil-mirrors` by default |
| `SessionContainers:MemoryBytes` | `SessionContainers__MemoryBytes` | Memory limit per session |
| `SessionContainers:Cpus` | `SessionContainers__Cpus` | CPU limit per session |
| `SessionContainers:PidsLimit` | `SessionContainers__PidsLimit` | Process limit per session |
| `SessionContainers:TmpSizeBytes` | `SessionContainers__TmpSizeBytes` | Size of the `/tmp` tmpfs |
| `SessionContainers:ClaudeCodeToken` | `SessionContainers__ClaudeCodeToken` | Passed to sessions as `CLAUDE_CODE_OAUTH_TOKEN`. Optional |
| `SessionContainers:GitHubToken` | `SessionContainers__GitHubToken` | Fine-grained GitHub token, passed to checkout and session containers as `GITHUB_TOKEN`. Optional; public repositories work without it |
| `SessionContainers:GitName` | `SessionContainers__GitName` | Author and committer name for commits in sessions. Optional, set together with the email |
| `SessionContainers:GitEmail` | `SessionContainers__GitEmail` | Author and committer email for commits in sessions. Optional, set together with the name |

The runner refuses to start when a required setting is missing or out of range.

## API

Every `/sessions` and `/github` endpoint requires the `X-Anvil-Runner-Key` header. Session ids are GUIDs.

| Method | Path | Result |
| --- | --- | --- |
| `GET` | `/healthz` | `200` |
| `GET` | `/sessions` | All sessions. A running session includes its `activity` from the agent's hooks, or `null` before the first report |
| `GET` | `/sessions/{id}` | One session, or `404` |
| `PUT` | `/sessions/{id}` | Takes `{ "cloneUrl": "https://..." }`. Checks the repository out and starts the session if needed. Idempotent. `400` for a clone URL that is not plain https, `422` with the reason when the checkout fails |
| `POST` | `/sessions/{id}/stop` | Removes the container and keeps its volumes, or `404` |
| `DELETE` | `/sessions/{id}` | Removes the container and its volumes, or `404` |
| `GET` | `/sessions/{id}/terminal?columns=&rows=` | WebSocket attached to the session's tmux session, or `404` when it is not running |
| `GET` | `/github/repositories` | `{ hasToken, repositories }`: the repositories the GitHub token can read, newest push first, each with `isPrivate` and `canPush`. `hasToken` is `false` without a token. `502` with the reason when GitHub refuses or cannot be reached |

Stopping keeps the home and workspace volumes, so starting the same id again resumes the conversation and skips the checkout.

### Repository checkout

Before a new session container is created, the runner starts a checkout container from the agent image with the same isolation. It mounts the mirror volume and the session's workspace volume, fetches the repository into its mirror, clones the mirror into the workspace on the branch `anvil/<session-id>` and points `origin` back at the clone URL. Checkouts of the same repository run one at a time. A checkout that fails or takes longer than ten minutes leaves an empty workspace and fails the start with the reason.

Session containers restart on failure, up to five times in a row. A container killed by a restart of Docker or the host comes back with Docker; one that ends cleanly, because Claude Code was left with `/exit`, stays stopped.

### Terminal protocol

- Binary frames carry raw terminal bytes in both directions.
- Text frames from the client are control messages. The only one is `{"type":"resize","columns":120,"rows":40}`.
- Closing the WebSocket detaches the tmux client; Claude Code keeps running. Several clients can attach to the same session at once.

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
