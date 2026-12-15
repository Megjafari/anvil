# Agent image

The container a session runs in: Claude Code, tmux, git and the GitHub CLI, as a non-root user. npm, npx, corepack and yarn from the base image are removed. The entrypoint starts Claude Code inside a tmux session named `anvil` in `/workspace`, and the container lives as long as Claude Code does. If the home volume already holds a conversation for `/workspace`, it resumes it with `claude --continue`.

## Toolchains

The base image has no compilers or package managers, so a session can change code but not build or test it. Three images add toolchains on top of it:

| Image | Adds |
| --- | --- |
| `ghcr.io/megjafari/anvil-agent` | Nothing: the base |
| `ghcr.io/megjafari/anvil-agent-dotnet` | .NET 10 SDK |
| `ghcr.io/megjafari/anvil-agent-node` | npm and pnpm for the Node.js in the base |
| `ghcr.io/megjafari/anvil-agent-full` | Both |

The .NET SDK is copied from Microsoft's SDK image, since it has none for Debian 12, without the `dotnet-user-jwts` tool, which carries a vulnerable library. npm comes from the same Node.js image as the base and is updated to a pinned version. Renovate keeps the SDK, npm and pnpm current. CI builds the three after the base, so they always start from the base it just published. What npm brings into a session, and why CI accepts its known findings, is in [docs/architecture.md](../docs/architecture.md#toolchains).

Each repository chooses its toolchain, and the runner starts its sessions from the matching image. A session starts with the image its repository has then; one that is already running keeps its image until it is stopped and started again.

## Managed settings

`/etc/claude-code/managed-settings.json` turns off Claude Code's attribution, so commits and pull requests from sessions carry no co-author trailer, generated-with line or session link. It turns off Claude Code's mouse-wheel acceleration, so the browser terminal, which sends one wheel event per row, scrolls the conversation evenly with a swipe or the mouse wheel. It also registers Claude Code hooks that call `anvil-activity` with `Idle`, `Working` or `WaitingForInput`. A turn that ends in an error, such as a revoked login, counts as `WaitingForInput`, since it needs you. It writes the activity and the time to `~/.anvil/activity.json`, which the runner reads.

`/etc/claude-code/managed-mcp.json` gives Claude the `anvil` MCP server, `anvil-mcp`, with two tools: `run_build` and `run_test`. Each runs the repository's build or test command, as set in Anvil, the way the Runs tab does, so the run shows there, and gives Claude the exit code and the end of the output. The runner writes the commands to `~/.anvil/commands` when the session starts, so a changed command applies from the next start. The managed settings allow both tools, since you set the commands yourself.

## Checkpoints

`anvil-checkpoint` saves and restores the workspace, as described in [docs/architecture.md](../docs/architecture.md#checkpoints). A `UserPromptSubmit` hook calls it before Claude Code acts on each message, and never holds Claude Code up when it fails.

## Git

The runner passes the owner's git name and email as `GIT_AUTHOR_*` and `GIT_COMMITTER_*` when they are configured, so commits in a session carry them.

## Repository checkout

`anvil-checkout <clone-url> <mirror-name> <branch>` is what the runner's checkout containers run. It fetches the repository into `/mirrors/<mirror-name>` and clones it into an empty `/workspace` on a new branch. When `/workspace` already holds a clone it does nothing.

`/etc/gitconfig` sets a credential helper for `https://github.com` that answers with `GITHUB_TOKEN` when it is set. No other host gets the token.

`gh` reads the same `GITHUB_TOKEN`, so Claude can open pull requests and read CI results. That needs Pull requests: Read and write on the token, besides Contents.

## Build

```bash
docker build -t anvil-agent:dev agent
```

The toolchain images build on the base, so build that first and point them at it:

```bash
docker build --build-arg BASE_IMAGE=anvil-agent:dev -f agent/full.Dockerfile -t anvil-agent-full:dev agent
```

## Run by hand

The flags match the isolation the runner applies.

```bash
docker run -d --name anvil-demo \
  --read-only --tmpfs /tmp:exec,size=512m \
  --cap-drop ALL --security-opt no-new-privileges \
  --memory 4g --cpus 2 --pids-limit 512 \
  -v anvil-demo-home:/home/agent \
  -v anvil-demo-workspace:/workspace \
  -e CLAUDE_CODE_OAUTH_TOKEN \
  anvil-agent:dev
```

`CLAUDE_CODE_OAUTH_TOKEN` is a long-lived token from your subscription, created with `claude setup-token`. Without it, Claude Code asks you to log in inside the session.

## Attach and detach

```bash
docker exec -it anvil-demo tmux attach -t anvil
```

Detach with `Ctrl-b d`. Claude Code keeps running; attach again with the same command.

## Clean up

```bash
docker rm -f anvil-demo
docker volume rm anvil-demo-home anvil-demo-workspace
```
