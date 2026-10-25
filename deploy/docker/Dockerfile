# Production image for the UMBFY Umbraco web host (Linux).
# Build from the repository root:
#   docker build -f deploy/docker/Dockerfile -t umbfy-web:17.6.2 .
# The disposable Docker E2E harness lives in tests/EnvironmentManager/Docker and is not part of this image.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG UmbracoChannel=17
ARG UmbracoHostVersion=17.6.2

ARG NODE_VERSION=24.22.1

# Node from the official release, checked against nodejs.org's SHA-256 list (no Docker Hub pull).
RUN case "$(dpkg --print-architecture)" in amd64) arch=x64 ;; arm64) arch=arm64 ;; *) echo "unsupported architecture" >&2; exit 1 ;; esac \
    && cd /tmp \
    && curl -fsSLO "https://nodejs.org/dist/v${NODE_VERSION}/node-v${NODE_VERSION}-linux-${arch}.tar.gz" \
    && curl -fsSLO "https://nodejs.org/dist/v${NODE_VERSION}/SHASUMS256.txt" \
    && grep " node-v${NODE_VERSION}-linux-${arch}.tar.gz\$" SHASUMS256.txt | sha256sum -c - \
    && tar -xzf "node-v${NODE_VERSION}-linux-${arch}.tar.gz" -C /usr/local --strip-components=1 --no-same-owner \
    && rm -f node-v*.tar.gz SHASUMS256.txt \
    && node --version && npm --version

WORKDIR /src
COPY . .
RUN npm ci
RUN dotnet publish src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj \
      -c Release \
      -p:UmbracoChannel="$UmbracoChannel" \
      -p:UmbracoHostVersion="$UmbracoHostVersion" \
      -p:IncludeDockerE2e=false \
      -o /app/publish

# Generated App_Plugins are gitignored, so the SDK does not copy them into the publish output.
RUN mkdir -p /app/publish/wwwroot/App_Plugins \
    && for dir in src/Extensions/*/UMBFY.Umbraco.*/wwwroot/App_Plugins; do \
         cp -a "$dir/." /app/publish/wwwroot/App_Plugins/; \
       done

# Nothing development-only ships: no test licence keys, no local/dev settings, no E2E control surface.
RUN rm -f /app/publish/Licensing/env14-public-test.pem \
           /app/publish/appsettings.Development.json \
           /app/publish/appsettings.*.local.json* \
    && test -f /app/publish/UMBFY.Umbraco.Web.dll \
    && test -f /app/publish/wwwroot/App_Plugins/UMBFY.EnvironmentManager/umbraco-package.json \
    && ! find /app/publish -iname '*.pem' -print | grep -q . \
    && ! grep -q DockerE2eControlController /app/publish/UMBFY.Umbraco.Web.dll

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

# Application files stay root-owned and read-only for the app user. Only these paths are writable:
#   umbraco/         Umbraco data, logs and Examine indexes (mount a volume on umbraco/Data)
#   wwwroot/media    media library (mount a volume, or move media to Blob storage)
#   Views/, wwwroot/css, wwwroot/scripts
#                    Umbraco's template, stylesheet and script file systems; packages write here on install
#   /data/keys       Data Protection key ring (mount a volume)
RUN mkdir -p /app/umbraco/Data /app/umbraco/Logs /app/wwwroot/media /app/wwwroot/css /app/wwwroot/scripts /app/Views /data/keys \
    && chown -R app:app /app/umbraco /app/wwwroot/media /app/wwwroot/css /app/wwwroot/scripts /app/Views /data/keys

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
    DOTNET_RUNNING_IN_CONTAINER=true \
    UMBFY__DataProtection__KeysPath=/data/keys \
    Serilog__WriteTo__0__Name=Console

USER app
EXPOSE 8080

HEALTHCHECK --interval=15s --timeout=5s --start-period=180s --retries=4 \
    CMD bash -c 'exec 3<>/dev/tcp/127.0.0.1/8080 && printf "GET /healthz HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n" >&3 && head -n1 <&3 | grep -q " 200 "'

ENTRYPOINT ["dotnet", "UMBFY.Umbraco.Web.dll"]
