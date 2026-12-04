# Anvil web

React and xterm.js. For now a single page: it starts the session named in `?session=` (or a new one) and attaches a terminal to it. The terminal reconnects with backoff when the connection drops.

## Run locally

The dev server proxies `/runner` to the runner and adds its API key, so the key never reaches the browser. Put the key in `web/.env.local`, which is not committed:

```bash
echo "ANVIL_RUNNER_KEY=$(openssl rand -hex 32)" > web/.env.local
```

Start the runner with the same key, then the dev server:

```bash
ASPNETCORE_ENVIRONMENT=Development Runner__ApiKey=$(sed -n 's/^ANVIL_RUNNER_KEY=//p' web/.env.local) dotnet run --project src/Anvil.Runner
```

```bash
npm --prefix web install
```

```bash
npm --prefix web run dev
```

Open http://localhost:5173. `ANVIL_RUNNER_URL` points the proxy at another runner than `http://127.0.0.1:5116`.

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
