# Anvil web

React and xterm.js. For now a single page: it attaches a terminal to the session named in `?session=`. The terminal reconnects with backoff when the connection drops.

## Run locally

The dev server proxies `/api` to `anvil-api` on `http://127.0.0.1:5080`, WebSockets included. `ANVIL_API_URL` points it somewhere else. Start the API as its [README](../src/Anvil.Api/README.md) describes, then:

```bash
npm --prefix web install
```

```bash
npm --prefix web run dev
```

Open http://localhost:5173/?session=<session id>. Sessions are started through the API for now.

## Checks

```bash
npm --prefix web run lint
```

```bash
npm --prefix web run typecheck
```

```bash
npm --prefix web run build
```
