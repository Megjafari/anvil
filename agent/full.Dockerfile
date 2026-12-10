# The agent image with the .NET SDK, npm and pnpm. Build the base first; locally pass --build-arg BASE_IMAGE=anvil-agent:dev.
ARG BASE_IMAGE=ghcr.io/megjafari/anvil-agent:main

FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd AS dotnet
FROM node:24-bookworm-slim@sha256:f3690d9da7fcdea20facb2f14f08cbd0f6e442164d8b4bae44f11e850597b48f AS node

FROM ${BASE_IMAGE}

ARG NPM_VERSION=12.2.3
ARG PNPM_VERSION=12.28.0

USER root

# The SDK as Microsoft builds it; it has no Debian 12 image, so it is copied in with the libraries it needs.
RUN apt-get update \
    && apt-get upgrade -y \
    && apt-get install -y --no-install-recommends libicu72 \
    && rm -rf /var/lib/apt/lists/*
COPY --from=dotnet /usr/share/dotnet /usr/share/dotnet
# dotnet-user-jwts only mints tokens for local web servers and carries a vulnerable library, so it is left out.
RUN ln -s /usr/share/dotnet/dotnet /usr/local/bin/dotnet \
    && rm -rf /usr/share/dotnet/sdk/*/DotnetTools/dotnet-user-jwts

# npm from the same Node image the base is built on, brought up to date; the base image leaves it out.
COPY --from=node /usr/local/lib/node_modules/npm /usr/local/lib/node_modules/npm
RUN ln -s ../lib/node_modules/npm/bin/npm-cli.js /usr/local/bin/npm \
    && ln -s ../lib/node_modules/npm/bin/npx-cli.js /usr/local/bin/npx \
    && npm install -g "npm@${NPM_VERSION}" "pnpm@${PNPM_VERSION}" \
    && npm cache clean --force \
    && rm -rf "$HOME/.npm" /root/.npm

ENV DOTNET_ROOT=/usr/share/dotnet \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1

USER agent
