FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0@sha256:cf3f65c82e25016f002204a1940137934f5a368b4fa7084b6b744b08a4832eff AS build
ARG TARGETARCH
WORKDIR /source
COPY Directory.Build.props Directory.Packages.props ./
COPY src/Anvil.Runner/Anvil.Runner.csproj src/Anvil.Runner/
RUN dotnet restore src/Anvil.Runner/Anvil.Runner.csproj --arch "$(echo "$TARGETARCH" | sed 's/amd64/x64/')"
COPY src/Anvil.Runner/ src/Anvil.Runner/
RUN dotnet publish src/Anvil.Runner/Anvil.Runner.csproj --configuration Release --no-restore --self-contained false \
    --arch "$(echo "$TARGETARCH" | sed 's/amd64/x64/')" --output /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:446dbac5f41166b69462c29c109999b5bfc893993c4fe112cfe4a25e953272c5
RUN apt-get update \
    && apt-get upgrade -y \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["dotnet", "Anvil.Runner.dll"]
