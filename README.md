<p align="center">
  <img src="docs/assets/logo.png" alt="Anvil" width="200">
</p>

<h1 align="center">Anvil</h1>

<p align="center">
  <a href="https://github.com/Megjafari/anvil/actions/workflows/ci.yml"><img src="https://github.com/Megjafari/anvil/actions/workflows/ci.yml/badge.svg?branch=main" alt="CI"></a>
</p>

<p align="center">A self-hosted workbench for running Claude Code on your own server, from any device.</p>

---

## What it is

Anvil runs Claude Code sessions on a homelab server and lets you drive them from a browser, including your phone. Your own computer doesn't need to be on. Sessions keep running when you close the tab, and you can pick up where you left off from any device on your private network.

## What it does

- Register Git repositories and start Claude Code sessions against them
- Build and test in sessions with images that add .NET, npm and pnpm, and see [what that risks](docs/architecture.md#toolchains) compared with your own computer
- Run a repository's build and tests in a session from the browser, with live output and the result
- Comment on lines and files of what a session changed and send Claude the review as one message
- Go back to how the files were before any message to Claude, after seeing what that changes, without losing commits or the current state
- Preview the app a session runs, such as `npm run dev`, in your browser or on your phone, on an address of its own
- Run each session in its own isolated container, on its own clone of the repository and its own branch `anvil/<session-id>`
- Drive Claude Code through a browser terminal that survives disconnects; stopping a session keeps its work, and starting it again resumes the conversation
- Find sessions by name, taken from your first message to Claude or chosen by you, with their repository and branch
- See live which sessions are working, need you or are done, with the ones that need you first, a count of them in the menu and tab title, and ended sessions kept apart under Earlier
- Review what a session has changed, file by file, stage or discard each file, then commit what you staged, push and open a pull request from your phone, and see whether its CI passes
- Get a Telegram message when a session has waited for your answer for a while, or failed to start, ask the bot what is running, and answer a session from the chat
- See how busy the server is, its CPU load, memory and disk, what each running session uses, and every session container, removing ones Anvil no longer knows; on Kubernetes also Argo CD applications and deployments
- Commit and push from sessions under your own git identity, without AI attribution
- Reach it from your phone over Tailscale, open only to the Tailscale logins you allow

## Stack

| Area | Technology |
| --- | --- |
| Backend | C#, ASP.NET Core, Entity Framework Core, PostgreSQL |
| Frontend | React, TypeScript, Vite, Tailwind CSS, xterm.js |
| Live updates | SignalR |
| Runtime | Docker or Kubernetes, tmux, Claude Code CLI |
| Notifications | Telegram Bot API |
| Infrastructure | Docker Compose or Kubernetes, later Argo CD |
| Access | Tailscale |

## Security model

Agents can run arbitrary shell commands, so isolation is part of the design from day one. Each session runs in its own container with access only to its own clone and credentials. The API never touches the Docker socket; a separate runner service with a narrow interface owns container lifecycle.

## Run it

On a Linux server, one command installs Docker and Tailscale if they are missing, asks for your tokens, and starts Anvil in your tailnet. Run it again to update.

```bash
curl -fsSL https://raw.githubusercontent.com/Megjafari/anvil/main/install.sh | sudo bash
```

Otherwise see [deploy/compose](deploy/compose/README.md) to run the whole stack with Docker Compose, [deploy/kubernetes](deploy/kubernetes/README.md) to run it in a cluster, and [docs/architecture.md](docs/architecture.md) for how it fits together.

## Status

The whole stack runs with Docker Compose on a single machine, from images CI publishes for amd64 and arm64, and is reached over Tailscale.

## License

Anvil is licensed under the [Apache License 2.0](LICENSE). Report security problems as described in [SECURITY.md](SECURITY.md).
