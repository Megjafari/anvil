# Anvil web

The dashboard: repositories, sessions and a terminal for each session. Built with React, React Router, TanStack Query, Tailwind CSS and xterm.js, mobile first.

| Path | Page |
| --- | --- |
| `/` | Sessions, those that need you first and then the newest, each with start, stop and delete, and a form to start one for a repository |
| `/repositories` | Your GitHub repositories to add with one tap, marked private or read only, a form to add any other by URL, and the registered ones to remove |
| `/sessions/{id}` | Full-screen terminal for a running session, with only its name, its state and the way back. A stopped or failed session can be started again here |
| `/sessions/{id}/changes` | What a running session has changed, file by file. Commits and pushes it to the session's branch, with a link to open a pull request |

The header shows the Tailscale login you are signed in with, when there is one. A running session shows what Claude is doing: Working, Needs you or Done. Each session shows the end of its id, the same id the Telegram bot's `/status` takes. Sessions update live over SignalR, and fall back to polling every few seconds while that connection is down. Starting a session opens it at once and shows its progress until it runs or fails. The terminal reconnects with backoff when the connection drops, and closes when the session stops.

## Run locally

The dev server proxies `/api` to `anvil-api` on `http://127.0.0.1:5080`, WebSockets included. `ANVIL_API_URL` points it somewhere else. Start the API as its [README](../src/Anvil.Api/README.md) describes, then:

```bash
npm --prefix web install
```

```bash
npm --prefix web run dev
```

Open http://localhost:5173.

## Checks

```bash
npm --prefix web run lint
```

```bash
npm --prefix web run typecheck
```

```bash
npm --prefix web test
```

```bash
npm --prefix web run build
```

Tests run in jsdom against a fake API that replaces `fetch`. The terminal is replaced by a stub there, because xterm needs a real canvas.
