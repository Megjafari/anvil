# Anvil.Runner

The only component that starts sessions. It creates, lists, stops and deletes them, and attaches terminals to them. Sessions run as Docker containers through the Docker socket, or as pods in a Kubernetes namespace.

## Configuration

| Setting | Environment variable | Description |
| --- | --- | --- |
| `Runner:ApiKey` | `Runner__ApiKey` | Shared key the API sends in `X-Anvil-Runner-Key`. Required, at least 32 characters |
| `Runner:Runtime` | `Runner__Runtime` | `Docker` (default) or `Kubernetes` |
| `SessionContainers:Image` | `SessionContainers__Image` | Agent image for sessions without a toolchain, and for checkouts. `anvil-agent:dev` in Development |
| `SessionContainers:ToolchainImages:DotNet`, `:Node`, `:Full` | `SessionContainers__ToolchainImages__DotNet` and so on | Agent images with a toolchain. A toolchain without an image cannot be chosen |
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

### Kubernetes

With `Runner:Runtime` set to `Kubernetes`, the runner uses its in-cluster service account, or the current kubeconfig context outside a cluster. `SessionContainers:Image`, the resource limits and the git identity apply as above. `Network`, `MirrorVolume`, `PidsLimit` and the two tokens apply only to Docker: on Kubernetes the tokens are set through `/credentials` and kept in the secret `Kubernetes:CredentialsSecret`.

| Setting | Environment variable | Description |
| --- | --- | --- |
| `Kubernetes:Namespace` | `Kubernetes__Namespace` | Namespace the session pods and their claims are created in |
| `Kubernetes:MirrorClaim` | `Kubernetes__MirrorClaim` | Existing claim that holds the repository mirrors. Every checkout mounts it, so on more than one node it needs `ReadWriteMany` |
| `Kubernetes:StorageClass` | `Kubernetes__StorageClass` | Storage class for the home and workspace claims. Optional; the cluster default otherwise |
| `Kubernetes:HomeStorageBytes` | `Kubernetes__HomeStorageBytes` | Size of each session's home claim, at least 1 GiB |
| `Kubernetes:WorkspaceStorageBytes` | `Kubernetes__WorkspaceStorageBytes` | Size of each session's workspace claim, at least 1 GiB |
| `Kubernetes:CredentialsSecret` | `Kubernetes__CredentialsSecret` | Secret in the namespace with the keys `CLAUDE_CODE_OAUTH_TOKEN` and `GITHUB_TOKEN`. Pods read them from it, so the values never appear in a pod spec. Optional |
| `Kubernetes:TelegramSecret` | `Kubernetes__TelegramSecret` | Secret in the namespace for the Telegram bot token and user id set in the app, apart from the one pods read. Without it the API uses its own environment. Optional |

Each session is a pod named `anvil-session-<id>` with two claims, `anvil-session-<id>-home` and `anvil-session-<id>-workspace`. Pods run as the agent user with a read-only root filesystem, no capabilities, no privilege escalation, the `RuntimeDefault` seccomp profile and no service account token, so they pass the `restricted` Pod Security Standard. Requests equal limits. The pod restarts on failure, and one that ends cleanly is replaced on the next start. Terminals and activity reports go through `pods/exec`.

The service account needs, in that namespace only: `get`, `list`, `create` and `delete` on `pods` and `persistentvolumeclaims`, and `get` and `create` on `pods/exec`.

## API

Every `/sessions`, `/github`, `/server`, `/credentials` and `/telegram` endpoint requires the `X-Anvil-Runner-Key` header. Session ids are GUIDs.

| Method | Path | Result |
| --- | --- | --- |
| `GET` | `/healthz` | `200` |
| `GET` | `/sessions` | All sessions. A running session includes its `activity` from the agent's hooks, or `null` before the first report |
| `GET` | `/sessions/{id}` | One session, or `404` |
| `GET` | `/sessions/{id}/diff` | `{ patch, isTruncated, stagedPaths, unstagedPaths }`: what the session changed since it branched off, committed or not, as a git patch of at most 512 KiB, and which changed paths are staged and which are not. A path in neither list was committed in the session. `404` when it is not running |
| `POST` | `/sessions/{id}/files` | Takes `{ "action": "Stage" \| "Unstage" \| "Discard", "paths": [...] }`, 1 to 1000 relative paths inside the repository. Discard puts a file back as the last commit has it, or removes it when that commit does not have it. Answers `{ succeeded, output }`, `400` for other paths, or `404` when the session is not running |
| `POST` | `/sessions/{id}/commit` | Takes `{ "message" }`. Commits what is staged. Answers `{ succeeded, output }` with git's output, or `404` when the session is not running |
| `POST` | `/sessions/{id}/push` | Pushes `HEAD` to the session's branch `anvil/<id>`, never to another branch. Answers `{ succeeded, branch, output }` with git's output, or `404` when the session is not running |
| `POST` | `/sessions/{id}/runs` | Takes `{ "name", "command" }`, the command on one line. Runs it with bash in `/workspace`, next to Claude and not in its terminal. Answers `{ id }`, `409` while another run is going, or `404` when the session is not running |
| `GET` | `/sessions/{id}/runs` | The last 20 runs, newest first: `{ id, name, command, state, exitCode, startedAt, finishedAt }`. `state` is `Running`, `Finished` or `Interrupted` |
| `GET` | `/sessions/{id}/runs/{runId}` | `{ run, output, isTruncated }` with the last 256 KiB of both output streams, or `404` |
| `POST` | `/sessions/{id}/runs/{runId}/stop` | Stops the run and what it started, or `404` |
| `POST` | `/sessions/{id}/input` | Takes `{ "text" }`, at most 4096 characters. Pastes it into Claude Code and presses Enter, as if typed in the terminal. `204`, or `404` when the session is not running |
| `PUT` | `/sessions/{id}` | Takes `{ "cloneUrl": "https://...", "toolchain": "None" }`. Checks the repository out and starts the session if needed, from the toolchain's image, which Docker pulls first when it is missing. Optional `limits` `{ cpus, memoryBytes, dockerMemoryBytes, dockerStorageBytes }` override the configured ones for this session; a `null` field keeps the setting, and Docker sessions only use CPU and memory. Idempotent; the image and limits only apply when the container or pod is created. `400` for a clone URL that is not plain https or a limit below 0.25 CPU, 512 MiB or 1 GiB of disk, `422` with the reason when the toolchain has no image, the image cannot be pulled or the checkout fails |
| `POST` | `/sessions/{id}/stop` | Removes the container and keeps its volumes, or `404` |
| `DELETE` | `/sessions/{id}` | Removes the container and its volumes, or `404` |
| `GET` | `/sessions/{id}/terminal?columns=&rows=` | WebSocket attached to the session's tmux session, or `404` when it is not running |
| `GET` | `/github/repositories` | `{ hasToken, repositories }`: the repositories the GitHub token can read, newest push first, each with `isPrivate` and `canPush`. `hasToken` is `false` without a token. `502` with the reason when GitHub refuses or cannot be reached |
| `GET` | `/github/contributions` | `{ hasToken, total, days }`: the contribution calendar of the GitHub token's owner, as on their profile, each day with its `date`, `count` and GitHub's `level` from 0 to 4. Private contributions count only when the profile shows them. `502` when GitHub refuses |
| `GET` | `/github/pull-requests/{id}?repository=<clone URL>` | `{ number, url, title, state, checks }`: the newest pull request from the session's branch `anvil/<id>`, open or not. `state` is `Open`, `Closed` or `Merged`; `checks` sums up its check runs, or its GitHub Actions runs when the token may not read check runs, as `None`, `Pending`, `Passing` or `Failing`, or `Unknown` when it may read neither. `404` when there is none or the repository is not on GitHub, `400` for anything but a plain https URL, `502` when GitHub refuses |
| `GET` | `/server` | `{ cpuCount, loadAverage, memoryTotalBytes, memoryAvailableBytes, diskTotalBytes, diskFreeBytes, sessions }`: the server's one-minute load, memory and the disk the runner runs on, and for each running session `{ id, cpuPercent, memoryBytes }` from its cgroup, sampled over a second. `cpuPercent` is a share of one core, so it can pass 100. Sessions without cgroup v2 figures are left out |
| `GET` | `/server/agent-images` | For the agent image and each toolchain image, `{ image, latestDigest, runningDigests, isBehind }`: the digest the tag points to on the registry now, asked anonymously, and the ones running sessions use. `isBehind` when a running session uses an older build, so the server should pull. `latestDigest` is `null` when the registry cannot be reached. Docker sessions report no digest |
| `GET` | `/credentials` | `{ isEditable, hasClaudeCode, hasGitHub }`: which tokens are set, never their values. `isEditable` is `false` with the Docker runtime, whose tokens come from the environment |
| `PUT` | `/credentials/{ClaudeCode\|GitHub}` | Body `{ value }`. Stores the token for new sessions and the runner's GitHub calls. `204`; `400` for an empty token; `409` with the Docker runtime |
| `GET` | `/telegram` | `{ isEditable, botToken, userId }`: the Telegram settings kept in `Kubernetes:TelegramSecret`, `null` when none are. The token goes only to the API, whose bot uses it |
| `PUT` | `/telegram` | Body `{ botToken, userId }`. `204`; `400` without both; `409` with the Docker runtime or without the secret |

Stopping keeps the home and workspace volumes, so starting the same id again resumes the conversation and skips the checkout.

### Repository checkout

Before a new session container or pod is created, the runner starts a checkout container or pod from the agent image with the same isolation. It mounts the mirror volume and the session's workspace volume, fetches the repository into its mirror, clones the mirror into the workspace on the branch `anvil/<session-id>` and points `origin` back at the clone URL. Checkouts of the same repository run one at a time. A checkout that fails or takes longer than ten minutes leaves an empty workspace and fails the start with the reason.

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

Tests against Kubernetes are skipped unless enabled, and they only use the kubeconfig context you name, never the current one. Each test creates and removes its own namespace. The agent image must be available to the cluster, for example with `kind load docker-image anvil-agent:dev`:

```bash
ANVIL_KUBERNETES_TESTS=1 ANVIL_KUBERNETES_CONTEXT=kind-anvil dotnet test
```
