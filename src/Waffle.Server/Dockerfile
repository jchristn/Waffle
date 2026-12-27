# The Waffle server. Build from the root of the repository:
#   docker build -f src/Waffle.Server/Dockerfile -t jchristn77/waffle-server:v0.2.0 .
# The program is the same for every processor, so it is compiled once on the computer that builds.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
ARG TARGETARCH
WORKDIR /repo
COPY src/Directory.Build.props src/
COPY src/Waffle/Waffle.csproj src/Waffle/
COPY src/Waffle.Runner/Waffle.Runner.csproj src/Waffle.Runner/
COPY src/Waffle.Server.Core/Waffle.Server.Core.csproj src/Waffle.Server.Core/
COPY src/Waffle.Server/Waffle.Server.csproj src/Waffle.Server/
RUN dotnet restore src/Waffle.Server/Waffle.Server.csproj -a "$TARGETARCH"
COPY . .
RUN dotnet publish src/Waffle.Server/Waffle.Server.csproj -c Release -a "$TARGETARCH" --no-restore --self-contained false -o /out

FROM mcr.microsoft.com/dotnet/runtime:10.0.16
LABEL org.opencontainers.image.title="Waffle server" \
      org.opencontainers.image.description="Tests how language models and agents behave, and scores them. REST API, live events and MCP." \
      org.opencontainers.image.source="https://github.com/jchristn/Waffle" \
      org.opencontainers.image.licenses="MIT"
# curl is for the health check only.
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /out/ ./
COPY LICENSE.md THIRD_PARTY_NOTICES.md ./
COPY docker/factory/waffle/waffle.json ./factory/waffle.json
COPY --chmod=755 src/Waffle.Server/docker-entrypoint.sh /usr/local/bin/waffle-entrypoint
# The base image has this user, with id 1654. A new volume takes over the owner of the folder.
RUN mkdir data && chown "$APP_UID:$APP_UID" data
ENV WAFFLE_SETTINGS=/app/data/waffle.json \
    WAFFLE_REST_HOSTNAME=0.0.0.0 \
    DOTNET_EnableDiagnostics=0
USER $APP_UID
VOLUME /app/data
EXPOSE 8840
HEALTHCHECK --interval=5s --timeout=5s --retries=2 --start-period=60s CMD ["curl", "-fsS", "-o", "/dev/null", "http://127.0.0.1:8840/ready"]
ENTRYPOINT ["waffle-entrypoint"]
