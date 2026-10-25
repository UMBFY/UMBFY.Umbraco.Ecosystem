# Docker deployment

## Image

The Dockerfile is a multi-stage build from the repository root.

1. Node 24 is copied into `mcr.microsoft.com/dotnet/sdk:10.0` so `npm ci` runs once before `dotnet publish`.
2. Publish uses `UmbracoChannel=17`, `UmbracoHostVersion=17.6.2`, and `Configuration=Release`.
3. The runtime image is `mcr.microsoft.com/dotnet/aspnet:10.0`. It contains the published output only.
4. The entrypoint creates `/data/db`, `/data/media`, `/data/keys`, and `/data/umbraco`, symlinks media and Umbraco data, then drops to the `app` user with gosu.

`IncludeCleanStarterKit=false` produces `umbfy-platform-web:17.6.2-noclean` and uses `packages.17.noclean.lock.json`. The default image keeps the Clean starter kit.

## Database

Staging uses a new SQLite file on the `umbfy-staging-db` volume. The Windows developer database and production media are not mounted. Unattended install reads the administrator username, email, and password from the private `.env` file.

`Umbraco:CMS:Global:UseHttps=false` is set only on this development harness so the backoffice OpenIddict host accepts the loopback HTTP URL.

## Persistence

Named volumes:

- `umbfy-staging-db`
- `umbfy-staging-media`
- `umbfy-staging-keys`
- `umbfy-staging-umbraco`

Restarting the container keeps the database and Data Protection keys. `harness.sh reset ResetDisposableDockerE2E` removes the disposable staging container and those volumes. It does not remove the host Local database unless that process's artifact directory is deleted separately, and it does not remove unrelated Docker resources.

## Host Local

`harness.sh start-local` copies `/app` out of the staging image and starts `dotnet UMBFY.Umbraco.Web.dll` on `127.0.0.1:44373`. That process is the Environment Manager source. It calls Docker at `http://127.0.0.1:8085`.

## SQL Server profile

`compose.sqlserver.yaml` describes two app processes and one SQL Server. It is not started by the SQLite flow. The `sa` login in that file is not a least-privilege application account, and a single SQLite container is not a load-balanced cluster proof.

## Security boundaries

- Staging bind is `127.0.0.1:8085:8080`.
- `AllowUnauthenticatedRemoteReads` is false.
- `AllowPrivateNetworkEndpoints` is false on the SQLite sites.
- `UMBFY:DockerE2E:Enabled` is false in the container.
- `**/*private*.pem` is excluded from the build context.
