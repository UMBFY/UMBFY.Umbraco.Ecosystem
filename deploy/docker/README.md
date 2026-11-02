# Production Docker deployment (Linux)

A single-node stack for one Umbraco site on a Linux server:

```
internet ─▶ caddy (80/443, TLS) ─▶ web (Umbraco, :8080, non-root) ─▶ sql (SQL Server)
                frontend network            backend network (internal, no internet)
```

| Piece | What it is |
| --- | --- |
| `Dockerfile` | Production image of `src/Platform/UMBFY.Umbraco.Web`. |
| `compose.yaml` | Caddy, web, SQL Server and a one-shot database/login setup. |
| `Caddyfile` | TLS (Let's Encrypt), security headers, reverse proxy with health checks. |
| `sql/init-db.sh` | Creates the database and a least-privilege app login. Idempotent. |
| `scripts/new-secrets.sh` | Generates every secret once into `secrets/` (gitignored). |
| `.env.example` | Non-secret settings: host name, admin e-mail, Global Id. |

The disposable Environment Manager test harness is separate (`tests/EnvironmentManager/Docker`) and is not production.

## What the image does differently from the test harness

- **Production mode:** `ASPNETCORE_ENVIRONMENT=Production`, HTTPS required (`Umbraco:CMS:Global:UseHttps=true`) behind
  the proxy, and forwarded headers enabled.
- **Nothing development-only ships:**
  - no test licence public key;
  - no `appsettings.Development.json` or `*.local.json`;
  - no Docker E2E control code (built with `-p:IncludeDockerE2e=false`).

  The build fails if any of these are found.
- **Runs as the `app` user (uid 1654) from the start.** Application files are root-owned and read-only. Writable paths:
  - `umbraco/`
  - `wwwroot/media`
  - `wwwroot/css`
  - `wwwroot/scripts`
  - `Views/`
  - `/data/keys`

  The compose file also drops all Linux capabilities and sets `no-new-privileges`.
- **Health:** `GET /healthz` returns 200 only when Umbraco is fully running, not while installing or upgrading or after
  a failed boot. Docker and Caddy use it, and Caddy hides it from the internet.
- **Secrets from files:** files in `/run/secrets` become configuration, with `__` in the file name standing for `:`. For
  example `ConnectionStrings__umbracoDbDSN`. Nothing secret is passed as an environment variable.
- **Logs to stdout** (`docker compose logs web`) as well as `umbraco/Logs`.
- **Node:** the build stage installs Node from nodejs.org, checked against the published SHA-256 list. Only
  mcr.microsoft.com, nodejs.org, npm and NuGet are needed, so no Docker Hub pull and no rate limits.

## First deployment

```bash
cd deploy/docker
cp .env.example .env                 # set SITE_HOST, SITE_URL, ADMIN_EMAIL, UMBRACO_GLOBAL_ID (uuidgen)
./scripts/new-secrets.sh             # writes secrets/*, never prints them
docker compose build web
docker compose up -d
docker compose ps                    # web shows (healthy) once Umbraco is installed
```

Point DNS for `SITE_HOST` at the server and open ports 80 and 443. Caddy gets the certificate on first request.

The first boot runs the unattended install. The administrator is `ADMIN_EMAIL`, with the password in
`secrets/admin_password`. Sign in and change it, then remove `Umbraco__CMS__Unattended__*` from `compose.yaml` if you
want installs to be manual from then on.

### Local test on one machine

In `.env`:

```
SITE_HOST=localhost
SITE_URL=https://localhost:8443/
TLS_DIRECTIVE=tls internal
HTTP_BIND=127.0.0.1:8080
HTTPS_BIND=127.0.0.1:8443
```

Then open `https://localhost:8443/umbraco`. The certificate is Caddy's local CA. To trust it:
`docker compose cp caddy:/data/caddy/pki/authorities/local/root.crt .`

## Operations

- **Upgrade:** build a new image and run `docker compose up -d web`. `UpgradeUnattended` runs migrations on start, and
  Caddy holds requests for up to 30 s while the container restarts. Back up the database first.
- **Backups:**
  - **Database:** the SQL Server database, for example with `BACKUP DATABASE` to a mounted path, or managed backups.
  - **Volumes:** `media` and `dataprotection-keys`. Losing the keys signs everyone out and breaks anything encrypted
    with them.
  - **Rebuildable:** `umbraco-data` holds Examine indexes and temp files, which rebuild themselves.
- **Secrets rotation:** replace the file in `secrets/` and run `docker compose up -d`. `sql-init` re-applies the app
  login password on every start.
- **Logs:** `docker compose logs -f web`. Ship stdout to your log platform.

## Before real production

- **Database:** use a managed database (Azure SQL, RDS) or a licensed SQL Server edition. `MSSQL_PID=Developer` is for
  testing only. With a managed database, delete the `sql` and `sql-init` services and put its connection string in
  `secrets/web_connection_string`.
- **Data Protection at rest:** Linux has no DPAPI, so keys are plain XML on the volume. To encrypt them, mount a PFX
  and set `UMBFY__DataProtection__CertificatePath`, plus `UMBFY__DataProtection__CertificatePassword` as a secret file.
- **More than one web node:** this stack is single-node. Scaling out needs:
  - Umbraco load balancing, with explicit `SchedulingPublisher` and `Subscriber` server roles;
  - shared media, for example Azure Blob storage;
  - a shared Data Protection key store;
  - Examine configured with `TempFileSystemDirectoryFactory`.

  This stack proves none of that.
- **Known issue:** on a brand-new install, Content Guard's Publish Guard cancels the starter content publish
  (`Reason=IndexUnhealthy`) because its dependency index is not built yet, so `/` returns 404 until the content is
  published again. This affects every fresh install, not just Docker. Publish the home page from the backoffice once
  the site is up.
