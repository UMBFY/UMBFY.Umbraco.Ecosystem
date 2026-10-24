# Local disposable Platform Web image for Environment Manager staging tests.
# Build from the repository root:
#   docker build -f tests/EnvironmentManager/Docker/Dockerfile \
#     --build-arg UmbracoChannel=17 --build-arg UmbracoHostVersion=17.6.2 \
#     -t umbfy-platform-web:17.6.2 .

FROM node:24-bookworm-slim AS node

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG UmbracoChannel=17
ARG UmbracoHostVersion=17.6.2
ARG Configuration=Release
ARG INCLUDE_CLEAN=true
ARG GOSU_VERSION=1.17

COPY --from=node /usr/local/bin/node /usr/local/bin/node
COPY --from=node /usr/local/lib/node_modules /usr/local/lib/node_modules
RUN ln -sf /usr/local/lib/node_modules/npm/bin/npm-cli.js /usr/local/bin/npm \
    && ln -sf /usr/local/lib/node_modules/npm/bin/npx-cli.js /usr/local/bin/npx \
    && node --version && npm --version

RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates curl \
    && arch="$(dpkg --print-architecture)" \
    && curl -fsSL -o /usr/local/bin/gosu "https://github.com/tianon/gosu/releases/download/${GOSU_VERSION}/gosu-${arch}" \
    && chmod 0755 /usr/local/bin/gosu \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /src
COPY . .
RUN npm ci
RUN if [ "$INCLUDE_CLEAN" = "false" ]; then \
      dotnet publish src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj \
        -c "$Configuration" \
        -p:UmbracoChannel="$UmbracoChannel" \
        -p:UmbracoHostVersion="$UmbracoHostVersion" \
        -p:IncludeCleanStarterKit=false \
        -o /app/publish; \
    else \
      dotnet publish src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj \
        -c "$Configuration" \
        -p:UmbracoChannel="$UmbracoChannel" \
        -p:UmbracoHostVersion="$UmbracoHostVersion" \
        -o /app/publish; \
    fi
# Generated App_Plugins are gitignored, so the SDK does not copy them into the publish output.
RUN mkdir -p /app/publish/wwwroot/App_Plugins \
    && for dir in \
        /src/src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager/wwwroot/App_Plugins \
        /src/src/Extensions/Hub/UMBFY.Umbraco.Hub/wwwroot/App_Plugins \
        /src/src/Extensions/MediaOrder/UMBFY.Umbraco.MediaOrder/wwwroot/App_Plugins \
        /src/src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/wwwroot/App_Plugins \
        /src/src/Extensions/Collaboration/UMBFY.Umbraco.Collaboration/wwwroot/App_Plugins; do \
        cp -a "$dir/." /app/publish/wwwroot/App_Plugins/; \
    done
RUN test -f /app/publish/UMBFY.Umbraco.Web.dll \
    && test -f /app/publish/wwwroot/App_Plugins/UMBFY.EnvironmentManager/umbfy-environment-manager.js \
    && test -f /app/publish/wwwroot/App_Plugins/UMBFY.EnvironmentManager/umbraco-package.json \
    && test -f /app/publish/wwwroot/App_Plugins/UMBFY.EnvironmentManager/assets/icons/environment-manager-icon.svg \
    && test -f /app/publish/Licensing/env14-public-test.pem \
    && ! find /app/publish -iname '*private*.pem' -print | grep -q .

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
COPY --from=build /usr/local/bin/gosu /usr/local/bin/gosu
COPY tests/EnvironmentManager/Docker/docker-entrypoint.sh /entrypoint.sh
RUN chmod 0755 /entrypoint.sh /usr/local/bin/gosu \
    && chown -R app:app /app

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Development \
    DOTNET_RUNNING_IN_CONTAINER=true

EXPOSE 8080
USER root
ENTRYPOINT ["/entrypoint.sh"]
