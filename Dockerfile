FROM --platform=$BUILDPLATFORM node:24-alpine AS web
WORKDIR /src
RUN corepack enable
COPY package.json pnpm-workspace.yaml pnpm-lock.yaml ./
COPY dabu.web/package.json dabu.web/
RUN pnpm install --frozen-lockfile
COPY dabu.web/ dabu.web/
RUN pnpm --filter dabu-web build

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS api
ARG TARGETARCH
WORKDIR /src
COPY Directory.Build.props global.json VERSION ./
COPY dabu.api/src/Dabu.Core/Dabu.Core.csproj dabu.api/src/Dabu.Core/
COPY dabu.api/src/Dabu.Data/Dabu.Data.csproj dabu.api/src/Dabu.Data/
COPY dabu.api/src/Dabu.Api/Dabu.Api.csproj dabu.api/src/Dabu.Api/
RUN case "$TARGETARCH" in \
      amd64) echo linux-musl-x64 > /tmp/rid ;; \
      arm64) echo linux-musl-arm64 > /tmp/rid ;; \
      *) echo "Unsupported architecture: $TARGETARCH" >&2; exit 1 ;; \
    esac \
 && dotnet restore dabu.api/src/Dabu.Api -r "$(cat /tmp/rid)"
COPY dabu.api/src/ dabu.api/src/
COPY formats/ formats/
COPY --from=web /src/dabu.api/src/Dabu.Api/wwwroot dabu.api/src/Dabu.Api/wwwroot
RUN dotnet publish dabu.api/src/Dabu.Api -c Release -r "$(cat /tmp/rid)" --self-contained false --no-restore -o /app

FROM --platform=$BUILDPLATFORM alpine:3.24 AS su-exec
ARG TARGETARCH
RUN case "$TARGETARCH" in \
      amd64) arch=x86_64 ;; \
      arm64) arch=aarch64 ;; \
      *) echo "Unsupported architecture: $TARGETARCH" >&2; exit 1 ;; \
    esac \
 && apk add --no-cache --root /target --arch "$arch" --initdb --no-scripts \
      --keys-dir "/usr/share/apk/keys/$arch" --repositories-file /etc/apk/repositories su-exec

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine
COPY --from=su-exec /target/sbin/su-exec /sbin/su-exec
ENV ASPNETCORE_URLS=http://+:8080 \
    DABU_DATA_DIR=/data
WORKDIR /app
COPY --from=api /app ./
COPY --chmod=755 entrypoint.sh /usr/local/bin/entrypoint.sh
EXPOSE 8080
VOLUME ["/data"]
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD wget -qO- http://127.0.0.1:8080/health || exit 1
ENTRYPOINT ["/usr/local/bin/entrypoint.sh"]
