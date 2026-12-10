# The agent image with npm and pnpm. Build the base first; locally pass --build-arg BASE_IMAGE=anvil-agent:dev.
ARG BASE_IMAGE=ghcr.io/megjafari/anvil-agent:main

FROM node:24-bookworm-slim@sha256:f3690d9da7fcdea20facb2f14f08cbd0f6e442164d8b4bae44f11e850597b48f AS node

FROM ${BASE_IMAGE}

ARG NPM_VERSION=12.2.3
ARG PNPM_VERSION=12.28.0

USER root

RUN apt-get update \
    && apt-get upgrade -y \
    && rm -rf /var/lib/apt/lists/*

# npm from the same Node image the base is built on, brought up to date; the base image leaves it out.
COPY --from=node /usr/local/lib/node_modules/npm /usr/local/lib/node_modules/npm
RUN ln -s ../lib/node_modules/npm/bin/npm-cli.js /usr/local/bin/npm \
    && ln -s ../lib/node_modules/npm/bin/npx-cli.js /usr/local/bin/npx \
    && npm install -g "npm@${NPM_VERSION}" "pnpm@${PNPM_VERSION}" \
    && npm cache clean --force \
    && rm -rf "$HOME/.npm" /root/.npm

USER agent
