# Anvil.Api

The backend the web app talks to. It stores repositories and sessions in PostgreSQL, asks the runner to start and stop session containers, keeps session status in sync with the runner, pushes every change to browsers over SignalR, runs the Telegram bot and relays terminal WebSockets to the runner. The runner's address and key never reach the browser.

## Configuration

| Setting | Environment variable | Description |
| --- | --- | --- |
| `ConnectionStrings:Anvil` | `ConnectionStrings__Anvil` | PostgreSQL connection string. Required |
| `Runner:BaseUrl` | `Runner__BaseUrl` | Address of `anvil-runner`. Required |
| `Runner:ApiKey` | `Runner__ApiKey` | Same key as the runner's `Runner:ApiKey`. Required, at least 32 characters |
| `Access:AllowedUsers` | `Access__AllowedUsers` | Comma-separated Tailscale logins allowed to use the API. Empty leaves it open |
| `Telegram:BotToken` | `Telegram__BotToken` | Bot token from BotFather. A token set on the Settings page wins over it; the bot is off without either |
| `Telegram:UserId` | `Telegram__UserId` | The only Telegram user the bot answers and notifies. Required with the token |
| `Telegram:NoticeDelayMinutes` | `Telegram__NoticeDelayMinutes` | How long a session waits for you, or stays done, before the bot tells you, until it is changed on the Settings page. Default 5 |
| `Telegram:WebUrl` | `Telegram__WebUrl` | Address of the web app, for links in messages. Optional |

The API refuses to start when a required setting is missing, and applies pending database migrations on start.

## API

| Method | Path | Result |
| --- | --- | --- |
| `GET` | `/healthz` | `200`, without sign-in |
| `GET` | `/api/me` | `{ "login" }` from `Tailscale-User-Login`, or `null` without it |
| `GET` | `/api/repositories` | All repositories |
| `POST` | `/api/repositories` | Registers `{ "name", "cloneUrl", "toolchain" }`. The URL must be https without credentials, names are unique. `toolchain` is `None`, `DotNet`, `Node` or `Full`, `None` when left out. Optional `buildCommand` and `testCommand`, one line each |
| `PATCH` | `/api/repositories/{id}` | Changes `{ "name", "toolchain", "buildCommand", "testCommand" }`; a field left out keeps its value, an empty command removes it. A new toolchain applies to sessions started afterwards. `400` for an empty or taken name |
| `GET` | `/api/repositories/github` | The runner's list of GitHub repositories, each with `repositoryId` when it is already registered. `502` with the reason when GitHub cannot be listed |
| `GET` | `/api/repositories/github/contributions` | The runner's GitHub contribution calendar, `{ hasToken, total, days }`. `502` with the reason when GitHub refuses |
| `DELETE` | `/api/repositories/{id}` | Removes a repository, or `409` while it has sessions |
| `GET` | `/api/sessions` | All sessions |
| `GET` | `/api/sessions/{id}` | One session, or `404` |
| `GET` | `/api/sessions/{id}/diff` | `{ patch, isTruncated, stagedPaths, unstagedPaths, commits }`: what the session changed and committed, or `409` when it is not running |
| `POST` | `/api/sessions/{id}/files` | Takes `{ "action": "Stage" \| "Unstage" \| "Discard", "paths": [...] }` with relative paths inside the repository. `422` with git's output when it fails, `409` when the session is not running |
| `POST` | `/api/sessions/{id}/commit` | Takes `{ "message" }` and commits what is staged. `422` with git's output when it fails, `409` when the session is not running |
| `POST` | `/api/sessions/{id}/push` | Pushes the session's branch. Answers `{ branch, pullRequestUrl }`, with a link that opens a pull request for GitHub repositories. `422` with git's output when it fails, `409` when the session is not running |
| `POST` | `/api/sessions/{id}/runs` | Takes `{ "kind": "Build" \| "Test" }` and runs the repository's command for it in the session. `400` when the repository has none, `409` while another run is going or when the session is not running |
| `GET` | `/api/sessions/{id}/runs` | The session's last 20 runs, newest first, or `409` when it is not running |
| `GET` | `/api/sessions/{id}/runs/{runId}` | One run with the end of its output, or `404` |
| `POST` | `/api/sessions/{id}/runs/{runId}/stop` | Stops a run, or `404` |
| `POST` | `/api/sessions` | Creates a session for `{ "repositoryId" }` and starts it in the background |
| `POST` | `/api/sessions/{id}/start` | Starts a stopped or failed session again in the background and resumes its conversation |
| `POST` | `/api/sessions/{id}/stop` | Stops the container and keeps its volumes |
| `DELETE` | `/api/sessions/{id}` | Removes the container and its volumes |
| `GET` | `/api/sessions/{id}/terminal?columns=&rows=` | WebSocket relayed to the runner, or `409` when the session is not running |
| `GET` | `/api/settings/notifications` | `{ needsYou, done, failed, delayMinutes }`: which Telegram notices are sent, and how long to wait first |
| `PUT` | `/api/settings/notifications` | Same body. Kept in the database. `400` for a wait outside 0 to 1440 minutes |
| `POST` | `/api/settings/notifications/test` | Sends a test message. `204`; `409` when Telegram is not set up; `502` when Telegram refuses |
| `GET` | `/api/settings/telegram` | `{ isEditable, hasBotToken, userId }`, never the token |
| `PUT` | `/api/settings/telegram` | Body `{ botToken, userId }`; an empty token keeps the one set. The runner keeps them and the bot starts again with them. `400`, or `409` when the runner cannot keep them |
| `GET` | `/api/settings/sessions` | `{ cpus, memoryBytes, dockerMemoryBytes, dockerStorageBytes }`: what each new or restarted session may use. `null` keeps the runner's own setting |
| `PUT` | `/api/settings/sessions` | Same body. `400` when a limit is below its floor (0.25 CPU, 0.5 GiB, 1 GiB of disk) or they do not fit on the server the runner reports; `502` when the runner cannot say |

Session states are `Starting`, `Running`, `Stopped` and `Failed`. Both start endpoints answer at once with the session in `Starting`; a background service asks the runner for the container, with the repository's toolchain. When the runner cannot start it, the session becomes `Failed` with the reason in `failureReason`.

A running session also has an `activity`, `Idle`, `Working` or `WaitingForInput`, and `activityChangedAt`. A background service reads them from the runner every three seconds and stops sessions whose container has exited or is gone. When such a container comes back, for example after Docker restarted, the session is running again. Containers of sessions the API does not know are logged once. `GET /api/server/containers` lists every container the runner keeps with `isKnown`, and `DELETE /api/server/containers/{sessionId}` removes one with its volumes, only when Anvil does not know its session (`409` otherwise). `GET /api/server/agent-images` passes on the runner's check of which agent images running sessions use against the newest on the registry.

With a bot token and user id set, on the Settings page or in the environment, a Telegram bot tells that user when Claude has finished a turn or waited for their answer for the notice delay, or a session failed to start, and answers `/sessions` and `/status <id>`.

The SignalR hub at `/api/hubs/sessions` sends `SessionChanged` with the whole session after every change, and `SessionDeleted` with the session id. Enums are sent as strings, as in the HTTP API.

With `Access:AllowedUsers` set, every endpoint except `/healthz`, the hub and the terminal included, needs one of those logins in the `Tailscale-User-Login` header that `tailscale serve` adds: `401` without a login, `403` for another one. Logins are compared without regard to case.

The terminal uses the runner's protocol unchanged: binary frames for terminal bytes, text frames for `{"type":"resize","columns":120,"rows":40}`.

## Run locally

The whole stack runs with Docker Compose, see [deploy/compose](../../deploy/compose/README.md). To run the API from source instead, start PostgreSQL on loopback:

```bash
docker run -d --name anvil-postgres -e POSTGRES_USER=anvil -e POSTGRES_DB=anvil -e POSTGRES_HOST_AUTH_METHOD=trust -p 127.0.0.1:5432:5432 postgres:18-alpine
```

Start the runner as its [README](../Anvil.Runner/README.md) describes, then the API with the same key on `http://127.0.0.1:5080`:

```bash
ASPNETCORE_ENVIRONMENT=Development Runner__ApiKey=<runner key> dotnet run --project src/Anvil.Api
```

## Migrations

```bash
dotnet tool restore
```

```bash
dotnet ef migrations add <Name> --project src/Anvil.Api --output-dir Persistence/Migrations
```

## Tests

```bash
dotnet test
```

The tests start PostgreSQL with Testcontainers, so Docker must be running. The runner and Telegram are replaced by fakes.
