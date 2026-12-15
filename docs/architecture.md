# Architecture

Anvil runs Claude Code sessions in isolated containers on a home server and lets a single user drive them from a browser over Tailscale.

## Components

```mermaid
flowchart LR
    Browser["Browser<br/>React + xterm.js"]
    Telegram["Telegram"]
    Api["anvil-api<br/>ASP.NET Core"]
    Db[(PostgreSQL)]
    Runner["anvil-runner<br/>ASP.NET Core"]
    Docker["Docker Engine"]
    Agent1["session container<br/>tmux + Claude Code"]
    Agent2["session container<br/>tmux + Claude Code"]

    Browser -- "HTTPS, WebSocket, SignalR" --> Api
    Api -- "Bot API" --> Telegram
    Api --> Db
    Api -- "HTTP + WebSocket, internal network" --> Runner
    Runner -- "Docker socket" --> Docker
    Docker --> Agent1
    Docker --> Agent2
```

| Component | Responsibility | Knows about |
| --- | --- | --- |
| `web` | Dashboard, repositories, sessions, terminal | `anvil-api` only |
| `anvil-api` | Auth, repositories, sessions, persistence, live events, terminal proxy, Telegram bot | PostgreSQL, `anvil-runner`, Telegram |
| `anvil-runner` | Container lifecycle, terminal attach, session status, repository checkout | Docker |
| Agent image | Claude Code, tmux, git, the GitHub CLI, Claude Code hooks | Its own workspace |

### Why a separate runner

Access to the Docker socket is root on the host. Only the runner holds it, and it exposes a small, fixed interface: create, stop, list, attach, status and changes, plus a read-only list of the GitHub repositories its token can reach. The API cannot start arbitrary containers, mount host paths or run commands; it can only ask the runner for those operations. The runner is never reachable from the browser or from agent containers.

The runner is still the most privileged part of the system. In a later step the socket goes behind a socket proxy that only allows the Docker endpoints the runner uses, or the runner moves to rootless Docker.

## Session lifecycle

1. The user starts a session for a repository.
2. The API stores the session as `Starting`, answers at once and queues the start. A background service in the API asks the runner to create it, a few sessions at a time. Sessions still `Starting` when the API restarts are queued again.
3. The runner starts a short-lived checkout container from the agent image. It refreshes the runner's mirror of the repository, clones it into the session's workspace volume on a new branch `anvil/<session-id>`, and exits. The runner then starts the session container with that clone mounted at `/workspace`. If the checkout fails, the session becomes `Failed` with the reason.
4. The container entrypoint starts a tmux session running `claude`.
5. The API marks the session `Running`, or `Failed` with the reason, and pushes the change to the browser over SignalR. If the user stopped or deleted the session while it was starting, the API stops or removes the new container instead.
6. Stopping kills the container. The clone is kept until the user deletes the session, so no work is lost.

### Clone per session, not worktree

A Git worktree shares the main repository's `.git` directory. Mounting that into a container would give every session write access to every other session's branches and objects. A local clone from the runner's mirror only fetches what changed since the last session, and it keeps each session's history to itself. The mirrors live in a volume that only checkout containers mount; session containers never see it. Starting a stopped session again skips the checkout, so the work in its workspace stays as it was.

## Terminal

```mermaid
sequenceDiagram
    participant B as Browser (xterm.js)
    participant A as anvil-api
    participant R as anvil-runner
    participant C as Session container

    B->>A: WebSocket /api/sessions/{id}/terminal
    A->>A: Authenticate, look up session
    A->>R: WebSocket /sessions/{id}/terminal
    R->>C: docker exec -it tmux attach
    C-->>R: TTY output
    R-->>A: binary frames
    A-->>B: binary frames
    B->>A: keystrokes, resize
    A->>R: keystrokes, resize
    R->>C: stdin, TTY resize
```

- Terminal traffic uses plain WebSockets with binary frames. SignalR carries only dashboard events, such as status changes.
- tmux owns the process. When a WebSocket drops, only the `tmux attach` exec ends; Claude Code keeps running. Reconnecting starts a new attach to the same tmux session.
- Several attaches to one session are allowed, for example a phone and a laptop at the same time.
- Scrolling is turned into mouse-wheel events by the browser, one per row: a vertical swipe on a touch screen per row the finger moves, gliding briefly after the finger lifts, and the mouse wheel or trackpad per row it covers. tmux passes them to Claude Code, which scrolls its conversation. Claude Code's own wheel acceleration is turned off in the agent image, so the conversation moves evenly with the finger or the wheel.

## Session status

Claude Code hooks in the agent image's managed settings write what Claude is doing to `~/.anvil/activity.json` in the session's home volume. The agent has no network path to the runner.

| Hook | Activity |
| --- | --- |
| `SessionStart` | `Idle` |
| `UserPromptSubmit`, `PreToolUse`, `PostToolUse` | `Working` |
| `Notification` for a permission prompt or a question | `WaitingForInput` |
| `Stop` | `Idle` |
| `StopFailure`, when a turn ends in an error such as a revoked login | `WaitingForInput` |

The runner reads the file through the Docker API without running anything in the container, and reports it with each running session. It treats the file as untrusted: anything larger than a few kilobytes or not one of the three names is ignored.

The first message you send Claude, unless it is a slash command, also becomes the session's title: the hook keeps it, cut to 80 characters, in `~/.anvil/title.json` and adds it to the activity file. The runner passes it on without line breaks and cut to 100 characters, and the API names the session after it unless you have chosen a name. Clearing the name you chose goes back to that title. Sessions are listed by name, with their repository and branch.

Every few seconds the API compares its running sessions with the runner's. It stores the activity and when it last changed, and marks a session `Stopped` when its container has exited or is gone, for example after `/exit` in Claude Code. The browser shows the activity and lists sessions that need you first.

## Changes

The changes page shows what a running session did since it branched off from the default branch, committed or not. The runner runs `git diff` inside the session, so a repository's git settings never run anywhere else, and cuts the patch off at 512 KiB. New files are included through a copy of the index, which leaves the session's staging area alone. While Claude is working the page reloads the changes every five seconds, and once more when it stops, so its last edits show up; a session that waits or is done is not polled. Code is coloured by its file extension, a binary file is named but not shown, and a file's diff shows its first 1,000 lines until you ask for the rest.

On a screen at least 1024 pixels wide the session page shows the terminal and the changes side by side; on a narrower one they are two views of the same page. The header names the session's branch, and the changes list the session's own commits, at most 50, newest first. Each file shows whether it is staged, partly staged, not staged or already committed in the session, and can be staged, unstaged or discarded after a confirmation. Discarding puts the file back as the last commit has it, or removes a new file; commits the session made stay. Commit takes only what is staged, and push is a separate step. Staging, commit and push run inside the session, with its own git identity and GitHub token. Push sends `HEAD` to the session's branch `anvil/<session-id>`, whatever branch is checked out, so Anvil never pushes to the default branch. Messages and paths are passed as arguments, never as part of the command, and paths must be relative and stay inside the repository. For GitHub repositories the page then links to a new pull request.

## Runs

A repository can have a build and a test command. The runs view starts them in the session's container, next to Claude and not in its terminal, so you can check Claude's work without interrupting it. The browser only says which of the two to run; the API looks the command up, so no endpoint takes a command to run from the browser. Setting one is a change to the repository.

Each run is a directory under `~/.anvil/runs` in the session's home volume with its output, exit code and times, so it goes on when the browser disconnects and is still there afterwards. The last 20 are kept, with at most 5 MiB of output each. One run goes at a time, in a process group of its own, so stopping it stops what it started too. A run that was going when the session stopped shows as stopped. While one is going, the browser asks for its output every 1.5 seconds.

## Review comments

On the changes page you tap a line of a diff, or choose a file, and write a comment; overall feedback goes in its own box. Comments are drafts, kept in the database, until you send them: then Claude gets them all as one message, each with the file, the line number, in the old file for a removed line, and the line itself, so it knows which line is meant even after the file changes. The message is pasted into Claude Code's terminal like the Telegram bot's `/send`, so it waits there if Claude is busy. Sent comments stay listed with when they were sent, and are deleted with the session. What Claude answers is in its terminal; Anvil does not copy it.

## Checkpoints

A checkpoint is the session's files as they were at one moment: changed, new and staged files, but not files git ignores, such as `node_modules`. `anvil-checkpoint` in the agent image saves one each time you send Claude a message, before Claude acts on it and named after the message, and the checkpoints view saves one when you ask. A checkpoint that would equal the last one is not saved again.

Each is a commit object under `refs/anvil/checkpoints/<milliseconds>`, made with a separate copy of the index, so saving one never touches the files, the staging area, HEAD or the stash, and never waits for a lock Claude holds. Its first parent is HEAD at that moment and its second records what was staged. Nothing pushes these refs, and the last 50 are kept.

Before restoring, the view lists every file a restore would bring back, remove or change back, and how many commits were made since. Restoring then:

- saves the current state as a checkpoint first, so a restore can be undone
- puts back the files and what was staged, and removes files that came after the checkpoint, except ignored ones
- leaves HEAD and the commits alone, so nothing is rewritten and a pushed branch never needs a forced push; undoing commits shows up as changes you can commit

The API refuses to restore while Claude is working, since Claude would go on editing files that are being replaced. A session from an image without `anvil-checkpoint` gets checkpoints once it is stopped and started again.

## Preview

A session can run a dev server, such as `npm run dev` on port 5173, and you can open it from a browser. On the session page you choose the port, and the preview address shows it: `https://<server>.<tailnet>.ts.net:8443` with Compose, `https://anvil-preview.<tailnet>.ts.net` on Kubernetes. One port of one session is previewed at a time, chosen in memory, so after the API restarts you choose it again.

The API listens on a second port, 8081, only for previews, and everything that arrives there goes to the app, never to Anvil's own API. For each connection the API opens a WebSocket to the runner, and the runner starts a small Node program in the session with `exec` that connects to the port on `localhost` and passes the bytes both ways. The session's network is not opened, the app does not have to listen on more than `localhost`, and the runner only reaches a running session.

The app runs code from the session, which Claude and the packages it installed can change, so it gets its own origin, another port or name, and no access to Anvil:

- Same login as Anvil: the preview port goes through the same access check, so only allowed Tailscale logins reach it.
- The browser treats the preview as another site, and the API refuses requests from it as from any other site, so a page there can not call Anvil's API or open a terminal. Anvil has no cookies a preview could read.
- The link opens the preview with `noopener`, so it can not reach the Anvil tab.
- The API removes the `Tailscale-User-*` headers before a request reaches the app, so it never sees your login or name.
- The preview refuses requests from other sites (`Sec-Fetch-Site: cross-site`), but accepts links from Anvil.

## Live updates

Every change to a session, whether from a user action, a background start or the status check, is published as a session event inside the API. Observers receive the whole session after the change is saved, or its id when it is deleted. One observer is a SignalR hub at `/api/hubs/sessions` that sends `SessionChanged` and `SessionDeleted` to every connected browser. The Telegram bot is another observer of the same events.

The browser updates its cached sessions from these events instead of polling. While the connection is down it falls back to polling every few seconds, and it reloads the sessions once it reconnects so nothing missed is lost.

## Telegram bot

The bot is a small conversational interface to Anvil, not a second terminal. It lives in `anvil-api` and calls the same session services as the HTTP endpoints, so it has no extra access of its own.

- It sends a message when a session has waited for your answer for a while, five minutes by default. Answering in time cancels it, so it only reaches you when you are away. A session that fails to start is reported at once. A session that has finished and is idle is reported after the same wait. Each kind of notice can be turned off, and the wait changed, on the Settings page.
- `/sessions` lists running sessions, those that need you first, and `/status <id>` describes one.
- `/send <id> <text>` answers a running session, as if the text were typed in its terminal. The runner pastes it into the session's tmux and presses Enter, so a line break stays inside the message.

It only answers the one Telegram user id it is configured for, in a private chat, and ignores every other chat. It reads messages by long polling, so nothing has to reach `anvil-api` from outside; the API joins a network with outbound access for this. The bot token and the user id are set on the Settings page; the runner keeps them in the secret `anvil-telegram`, apart from the one session pods read, and the bot starts again with them. Without them it falls back to settings on `anvil-api`, and without either the bot is off.

## Access

Anvil has no login of its own. `tailscale serve` on the host publishes the web app inside the tailnet with HTTPS and adds the caller's Tailscale login to every request in `Tailscale-User-Login`, replacing any value the client sent. The API reads that header and, when `Access:AllowedUsers` lists logins, refuses every request without one of them: `401` without a login, `403` for another login. The fallback covers the HTTP API, the SignalR hub and the terminal WebSocket; only `/healthz` stays open.

Tailscale signs in the device, not the page, so a harmful page open in the same browser could otherwise call the API or open a terminal as you. The API therefore refuses, with `403`, every request a browser sends for another site, including one on another port of the same machine. It goes by `Sec-Fetch-Site`, or by `Origin` compared with the address you opened when a browser does not send that. Requests that do not come from a page, such as from `curl`, carry neither and only need the login.

The web app only listens on loopback, so the header can only be forged by something running on the host itself. With no allowed users set, the API is open to anyone who reaches it and logs a warning at start.

The repositories page lists what the token can reach, so repositories can be added without typing their URL. GitHub's `/user/repos` lists every public repository of the user and the private ones selected in the token, but its permissions describe the user, not the token. The runner therefore asks git's push endpoint, `info/refs?service=git-receive-pack`, for each repository, which answers `200` when the token may push and `403` when it may not, without pushing anything.

A fine-grained GitHub token only limits what it adds: sessions can clone any public repository without it, but they can only push to, and read private, repositories selected in the token.

## Isolation

Every session container:

- runs as a non-root user with all capabilities dropped and `no-new-privileges`
- has a read-only root filesystem, with writable `/workspace`, `/home/agent` and `/tmp`
- has CPU, memory and process limits
- sits on its own network with internet access, separate from the network that `anvil-api`, `anvil-runner` and PostgreSQL share
- gets no Docker socket and no host paths, only its own clone and its own state volume
- gets only the secrets it needs: the Claude Code token and a fine-grained GitHub token for the repositories the user selected

## Toolchains

Sessions build and test code with the toolchain images described in [agent/README.md](../agent/README.md#toolchains): .NET, npm and pnpm, or both. Each repository chooses one, `None` by default, and can change it later; the API passes it to the runner when a session starts, and the runner maps it to an image and pulls that image the first time. A package manager runs code the packages bring: an npm package can run any command when it is installed, as can a NuGet package's build targets or a test it adds. That is true wherever packages are installed, and is the real risk of letting Claude install them.

### What a harmful package can reach

| | On your own computer | In an Anvil session |
| --- | --- | --- |
| Runs as | You | A user with no root and no capabilities, on a read-only system |
| Files | Everything you can open: every repository, SSH keys, browser data, cloud credentials | Only the session's own clone and home directory |
| Secrets | Anything stored on the machine or in your shell | The session's Claude Code token and the GitHub token |
| Other work | Every project and running program | Nothing: other sessions, the database, the API and the runner are out of reach |
| Network | Everything your computer reaches | The internet; with Docker also the local network and the tailnet, with Kubernetes only the internet |
| Staying | Can install itself to start with the computer | Ends with the container; only the clone and home volume keep files |

A session is therefore safer than running the same install on your own computer, but not harmless. What is at stake is the two tokens and the repositories they reach. Keep the GitHub token fine-grained and limited to the repositories you use in Anvil, review changes, new dependencies in particular, before pushing, and replace both tokens if a session did something you do not recognise.

### Accepted scan findings

CI's image scan fails on any high or critical vulnerability that has a fix. npm bundles its own copy of node-tar, and even the newest npm ships a version with known vulnerabilities that only a later major version fixes. They concern unpacking a harmful package, which in a session gains nothing beyond what that package's install script can do anyway. `.trivyignore.yaml` accepts exactly these findings, only in npm's bundled node-tar, until 2027-03-10. The same vulnerabilities anywhere else still fail the build, and Renovate brings in the npm that fixes them, after which the entries go.

The same goes for Go libraries built into Docker's own binaries: the buildx and Compose plugins in the agent image, and containerd, ctr and runc in the session Docker image. Even the newest Docker release carries them, they are accepted only in those files until 2027-03-14, and the Docker they belong to runs inside the session's Kata VM.

## Kubernetes

The runner can run sessions as pods instead of Docker containers; the rest of Anvil does not know the difference. The text above describes Docker. In Kubernetes:

- Anvil runs in one namespace and sessions in another. The runner has no Docker socket and no root, only a role to manage pods and claims and to exec into pods in the session namespace, and to keep the one secret with the tokens. It cannot read other secrets.
- Session volumes are persistent volume claims. The Claude Code and GitHub tokens are set on the Settings page; the runner keeps them in the secret `anvil-credentials` in the session namespace, and new sessions read them from it.
- A NetworkPolicy replaces the separate session network. Sessions reach DNS and public addresses only, so unlike in Docker they cannot reach the local network or the tailnet either.
- Both namespaces enforce the `restricted` Pod Security Standard.
- Pods restart on failure, as the containers do.

## Credentials

| Secret | Used by | Source |
| --- | --- | --- |
| Claude Code token | Session containers | Long-lived token from the user's subscription, stored by the runner and passed in as an environment variable |
| GitHub fine-grained PAT | Checkout containers for fetch, session containers for push, the runner to list repositories | Environment variable on the runner, scoped to selected repositories. A git credential helper in the agent image hands it only to `https://github.com`, so it never ends up in a URL or `.git/config`. The runner sends it only in request headers to GitHub |
| Runner API key | `anvil-api` to `anvil-runner` | Environment variable on both |
| Database credentials | `anvil-api` | Environment variable |
| Telegram bot token | `anvil-runner`, read by `anvil-api` | Secret `anvil-telegram`, or an environment variable on `anvil-api` |

The API never sees the Claude or GitHub tokens.

Commits in sessions are made under the git name and email set on the runner, passed to session containers as `GIT_AUTHOR_*` and `GIT_COMMITTER_*`. Claude Code's own attribution is turned off in the agent image's managed settings.

## Recovery

- Session containers have Docker's `on-failure` restart policy. A container that was killed, because Docker or the host restarted, comes back when Docker starts again. Leaving Claude Code with `/exit` ends the container cleanly, so it stays stopped. Stopping a session from Anvil removes the container, so nothing brings it back.
- A container that comes back has no tmux session, but its clone and state volumes are intact. The entrypoint starts `claude --continue` to resume the last conversation.
- The API compares its sessions with the runner's containers every few seconds. A running session whose container has exited or is gone becomes `Stopped`. A session that became `Stopped` that way becomes `Running` again when its container is back; one stopped after the API last asked the runner is left alone. Sessions still `Starting` when the API starts are queued again.
- Containers labelled `anvil.session=<id>` for a session the API does not know are logged once and left for the user to decide. The dashboard lists them, and removing one there deletes it and its volumes; the API refuses to remove a container whose session it knows.
- The Compose services restart unless they were stopped, so the whole stack comes back with Docker.
- A lost WebSocket is handled by the browser: it reconnects with backoff and attaches again.

## Repository layout

```
anvil/
├── src/
│   ├── Anvil.Api/
│   └── Anvil.Runner/
├── tests/
│   ├── Anvil.Api.Tests/
│   └── Anvil.Runner.Tests/
├── web/
├── agent/
│   ├── Dockerfile
│   ├── entrypoint.sh
│   └── hooks/
├── deploy/
│   ├── compose/
│   └── kubernetes/
├── docs/
└── Anvil.slnx
```

## Build order

Each step is small, ends in something that can be shown, and is reviewed before the next starts.

| Step | Delivers | Shown by |
| --- | --- | --- |
| 1 | Agent image: Claude Code, tmux, git, non-root user, entrypoint | Run the container by hand, detach and reattach to the tmux session |
| 2 | Runner: create, list and stop session containers with labels, limits and networks | Start and stop a session through the runner's HTTP API |
| 3 | Terminal attach in the runner and a bare xterm.js test page | Type into Claude Code from the browser, close the tab, reconnect |
| 4 | API with PostgreSQL: repositories and sessions, terminal proxy to the runner | The same flow through the API, with the runner hidden |
| 5 | Web app: repository list, start session, session view with terminal, mobile layout | The first milestone from a phone |
| 6 | Repository checkout with the GitHub token, branch per session | A session starts on a fresh branch of a real repository |
| 7 | Status from hooks, live over SignalR | The dashboard shows Working, WaitingForInput and Idle |
| 8 | Auth on top of Tailscale | Only the user can open the app |
| 9 | Recovery and reconcile on restart | Restart the stack, sessions come back in the right state |
| 10 | CI through the reusable workflows in `platform-pipelines` | Green checks on a pull request |

Phase 2 after that: several sessions side by side, session history, diff view and file browser.

## Open decisions

- Which machine runs Anvil after local development.
