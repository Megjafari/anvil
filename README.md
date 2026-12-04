<p align="center">
  <img src="docs/assets/logo.png" alt="Anvil" width="200">
</p>

<h1 align="center">Anvil</h1>

<p align="center">A self-hosted workbench for running Claude Code on your own server, from any device.</p>

---

## What it is

Anvil runs Claude Code sessions on a homelab server and lets you drive them from a browser, including your phone. Your own computer doesn't need to be on. Sessions keep running when you close the tab, and you can pick up where you left off from any device on your private network.

## Goals

- Register Git repositories and start Claude Code sessions against them
- Run each session in its own isolated container with its own clone of the repository
- Interact through a browser terminal that survives disconnects and reconnects
- See at a glance which sessions are working, waiting for input or done
- Get a notification when a session needs you
- Review the changes a session made before they go anywhere

## Stack

| Area | Technology |
| --- | --- |
| Backend | C#, ASP.NET Core, Entity Framework Core, PostgreSQL |
| Frontend | React, TypeScript, Vite, Tailwind CSS, xterm.js |
| Runtime | Docker, tmux, Claude Code CLI |
| Infrastructure | Docker Compose, later Kubernetes and Argo CD |
| Access | Tailscale |

## Security model

Agents can run arbitrary shell commands, so isolation is part of the design from day one. Each session runs in its own container with access only to its own clone and credentials. The API never touches the Docker socket; a separate runner service with a narrow interface owns container lifecycle.

## Run it

See [deploy/compose](deploy/compose/README.md) to run the whole stack with Docker Compose, and [docs/architecture.md](docs/architecture.md) for how it fits together.

## Status

Early development. The first milestone: start a Claude Code session from a phone, close the browser, reconnect later and find it still running.
