FROM node:24-bookworm-slim@sha256:f3690d9da7fcdea20facb2f14f08cbd0f6e442164d8b4bae44f11e850597b48f

ARG CLAUDE_CODE_VERSION=2.1.332

RUN apt-get update \
    && apt-get upgrade -y \
    && apt-get install -y --no-install-recommends ca-certificates curl git less procps ripgrep tini tmux \
    && rm -rf /var/lib/apt/lists/*

# GitHub CLI from GitHub's own apt repository, so `apt-get upgrade` keeps it current
ADD --chmod=644 https://cli.github.com/packages/githubcli-archive-keyring.gpg /usr/share/keyrings/githubcli-archive-keyring.gpg
RUN echo "deb [signed-by=/usr/share/keyrings/githubcli-archive-keyring.gpg] https://cli.github.com/packages stable main" \
        > /etc/apt/sources.list.d/github-cli.list \
    && apt-get update \
    && apt-get install -y --no-install-recommends gh \
    && rm -rf /var/lib/apt/lists/*

# Docker's CLI, Compose and Buildx, for sessions that have a Docker daemon next to them (see docker/README.md).
# Without one, `docker` has nothing to talk to.
ADD --chmod=644 https://download.docker.com/linux/debian/gpg /usr/share/keyrings/docker.asc
RUN . /etc/os-release \
    && echo "deb [arch=$(dpkg --print-architecture) signed-by=/usr/share/keyrings/docker.asc] https://download.docker.com/linux/debian ${VERSION_CODENAME} stable" \
        > /etc/apt/sources.list.d/docker.list \
    && apt-get update \
    && apt-get install -y --no-install-recommends docker-ce-cli docker-buildx-plugin docker-compose-plugin \
    && rm -rf /var/lib/apt/lists/*

RUN npm install -g "@anthropic-ai/claude-code@${CLAUDE_CODE_VERSION}" \
    && npm cache clean --force \
    && rm -rf /usr/local/lib/node_modules/npm /usr/local/lib/node_modules/corepack /opt/yarn-* /root/.npm \
    && rm -f /usr/local/bin/npm /usr/local/bin/npx /usr/local/bin/corepack /usr/local/bin/yarn /usr/local/bin/yarnpkg

RUN userdel --remove node \
    && useradd --create-home --uid 1000 --shell /bin/bash agent \
    && mkdir /workspace /mirrors \
    && chown agent:agent /workspace /mirrors

COPY tmux.conf /etc/tmux.conf
COPY gitconfig /etc/gitconfig
COPY managed-settings.json /etc/claude-code/managed-settings.json
COPY managed-mcp.json /etc/claude-code/managed-mcp.json
COPY --chmod=755 mcp.mjs /usr/local/bin/anvil-mcp
COPY --chmod=755 activity.sh /usr/local/bin/anvil-activity
COPY --chmod=755 checkpoint.sh /usr/local/bin/anvil-checkpoint
COPY --chmod=755 entrypoint.sh /usr/local/bin/anvil-entrypoint
COPY --chmod=755 checkout.sh /usr/local/bin/anvil-checkout
COPY --chmod=755 git-credential.sh /usr/local/bin/git-credential-anvil

ENV HOME=/home/agent \
    LANG=C.UTF-8 \
    TERM=xterm-256color \
    COLORTERM=truecolor \
    DISABLE_AUTOUPDATER=1 \
    GH_NO_UPDATE_NOTIFIER=1

USER agent
WORKDIR /workspace

ENTRYPOINT ["tini", "--", "anvil-entrypoint"]
