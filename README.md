<p align="center">
  <img src="docs/assets/logo.png" alt="Anvil" width="200">
</p>

<h1 align="center">Anvil</h1>

<p align="center">A self-hosted workbench for running Claude Code on your own server, from any device.</p>

---

## What it is

Anvil runs Claude Code sessions on a homelab server and lets you drive them from a browser, including your phone. Your own computer doesn't need to be on. Sessions keep running when you close the tab, and you can pick up where you left off from any device on your private network.

## What it does

- Register Git repositories and start Claude Code sessions against them
- Run each session in its own isolated container, on its own clone of the repository and its own branch `anvil/<session-id>`
- Drive Claude Code through a browser terminal that survives disconnects; stopping a session keeps its work, and starting it again resumes the conversation
- See live which sessions are working, need you or are done, with the ones that need you first
- Get a Telegram message when a session has waited for your answer for a while, or failed to start, and ask the bot what is running
- Commit and push from sessions under your own git identity, without AI attribution

## Stack

| Area | Technology |
| --- | --- |
| Backend | C#, ASP.NET Core, Entity Framework Core, PostgreSQL |
| Frontend | React, TypeScript, Vite, Tailwind CSS, xterm.js |
| Live updates | SignalR |
| Runtime | Docker, tmux, Claude Code CLI |
| Notifications | Telegram Bot API |
| Infrastructure | Docker Compose, later Kubernetes and Argo CD |
| Access | Tailscale, planned |

## Security model

Agents can run arbitrary shell commands, so isolation is part of the design from day one. Each session runs in its own container with access only to its own clone and credentials. The API never touches the Docker socket; a separate runner service with a narrow interface owns container lifecycle.

## Run it

See [deploy/compose](deploy/compose/README.md) to run the whole stack with Docker Compose, and [docs/architecture.md](docs/architecture.md) for how it fits together.

## Status

The whole stack runs with Docker Compose and is used on a single machine, with the web app bound to loopback. Still to come:

- Access over Tailscale, with sign-in tied to your Tailscale identity
- Published images and a deployment for a homelab server
- Recovery after the stack restarts with sessions running
- Reviewing the changes a session made before they go anywhere
