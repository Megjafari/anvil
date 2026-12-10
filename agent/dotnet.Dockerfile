# The agent image with the .NET SDK. Build the base first; locally pass --build-arg BASE_IMAGE=anvil-agent:dev.
ARG BASE_IMAGE=ghcr.io/megjafari/anvil-agent:main

FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd AS dotnet

FROM ${BASE_IMAGE}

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

ENV DOTNET_ROOT=/usr/share/dotnet \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1

USER agent
