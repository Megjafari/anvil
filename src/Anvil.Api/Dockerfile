FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd AS build
ARG TARGETARCH
WORKDIR /source
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Anvil.Api/Anvil.Api.csproj src/Anvil.Api/
RUN dotnet restore src/Anvil.Api/Anvil.Api.csproj --arch "$(echo "$TARGETARCH" | sed 's/amd64/x64/')"
COPY src/Anvil.Api/ src/Anvil.Api/
RUN dotnet publish src/Anvil.Api/Anvil.Api.csproj --configuration Release --no-restore --self-contained false \
    --arch "$(echo "$TARGETARCH" | sed 's/amd64/x64/')" --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7
RUN apt-get update \
    && apt-get upgrade -y \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
# 8080 serves Anvil, 8081 the app a session previews.
ENV ASPNETCORE_HTTP_PORTS=8080;8081
ENTRYPOINT ["dotnet", "Anvil.Api.dll"]
