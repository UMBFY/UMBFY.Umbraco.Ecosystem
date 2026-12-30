# Ecosystem production operations

Operational guide for the three Ecosystem hosts: **API**, **Customer Portal**, and **Admin Portal**.

For a step-by-step deployment onto shared Windows/IIS hosting behind Cloudflare, see
[PRODUCTION-DEPLOYMENT-IIS.md](PRODUCTION-DEPLOYMENT-IIS.md).

## Production database

**SQL Server / Azure SQL is required in Production.**

| Environment | Provider | Notes |
|---|---|---|
| Development / tests | SQLite allowed | Fast local iteration |
| Production | SQL Server required | Prefer Azure SQL for hosted production |

Configure:

```json
{
  "ConnectionStrings": {
    "Default": "<set via secret store / env — never commit>"
  },
  "Ecosystem": {
    "Database": {
      "Provider": "SqlServer",
      "ApplyMigrationsOnStartup": false,
      "SqlServerMaxRetryCount": 5,
      "SqlServerMaxRetryDelaySeconds": 30,
      "ManagedBackupNotes": "Azure SQL PITR retention = 7–35 days (set in portal)."
    }
  }
}
```

Production startup **rejects**:

- `Provider=Sqlite`
- missing `ConnectionStrings:Default`
- SQLite file fallback (`Data Source=umbfy-ecosystem.db`)
- LocalDB
- `Encrypt=False` / optional encryption

Never log connection strings.

## Topology

```text
                   ┌─────────────────────┐
  browsers ───────►│ Customer Portal     │──HTTP──► Ecosystem API
                   │ (cookie session)    │         │
                   └─────────────────────┘         │
                   ┌─────────────────────┐         │
  operators ──────►│ Admin Portal        │──HTTP──►│
                   │ (cookie session)    │         ▼
                   └─────────────────────┘    ┌──────────┐
  sites / agents ───────────────────────────►│ Database │
                                              └──────────┘
```

- **API** owns identity, commerce, billing, packages, support, and persistence.
- **Portal** and **Admin** are thin UI hosts that call the API; they do not open the database.
- Place a reverse proxy (TLS termination) in front of all three. Configure forwarded headers and trusted proxies on the API via `Ecosystem:Hosting:TrustedProxyAddresses`.

Default local ports: API `5088`, Portal `5175`, Admin `5195`. Containers expose `8080`.

## Health probes

| Host | `/health/live` | `/health/ready` |
| --- | --- | --- |
| API | Process up | DB + critical config (+ outbox store); connectivity, pending migrations, outbox access — without exposing server/database names |
| Portal | Process up | `Portal:ApiBaseUrl` set **and** API `/health/live` reachable |
| Admin | Process up | `Admin:ApiBaseUrl` set **and** API `/health/live` reachable |

**Policy:** Portal and Admin stay **LIVE** when the API is down, but report **NOT READY** (HTTP 503). Load balancers should use `live` for process restarts and `ready` for traffic admission.

Anonymous access is required on health endpoints (hosts use an authenticated fallback policy).

Smoke check: `scripts/ecosystem-smoke-health.sh`.

## First operator

A fresh Production database contains no operator, and `AdminOperatorSeeder` never runs outside
Development. Set `Ecosystem:Admin:BootstrapOperatorEmail` and `BootstrapOperatorPassword` (16+
characters) and the API provisions that account as an active `SuperAdmin` on startup — only while
the operator table is empty, so it can bootstrap an installation but never inject an operator into a
running one. Clear both values once the account exists.

## Configuration validation

Production startup on the API runs `EcosystemDatabaseStartupValidator` and `ProductionStartupValidator`:

- **Database (fatal in Production):** `Provider=SqlServer`, non-dev connection string, encryption requirements.
- **Required (fatal in Production):** Portal/Admin JWT signing keys, public HTTPS origins, Stripe secrets when commerce is enabled with Stripe, demo seeds disabled.
- **Degraded (non-fatal):** missing email provider, commerce disabled, Development email in Production.

Portal/Admin reject localhost `ApiBaseUrl` at startup when `ASPNETCORE_ENVIRONMENT=Production`.

## EF Core wiring

Provider selection is centralized in `EcosystemDbContextConfiguration`.

- SQLite → `UseSqlite` + SQLite migration assembly filter
- SQL Server → `UseSqlServer` + `EnableRetryOnFailure` + SQL Server migration assembly filter

Do not call `UseSqlite` / `UseSqlServer` from application services.

## Migrations

Controlled by `Ecosystem:Database:ApplyMigrationsOnStartup` (default `true`). Prefer the Database options over legacy hosting-only knobs.

- **Enabled:** API applies EF migrations before accepting ready traffic.
- **Disabled:** operate an external migrate step in the deploy pipeline; API still requires a connectable database at startup.

Prefer disabling startup migrate for blue/green or multi-instance rollouts where only one job should migrate.

SQL Server migrations live under `Persistence/Migrations/SqlServer`. SQLite migrations remain under `Persistence/Migrations/Sqlite`.

## DateTimeOffset / outbox

SQL Server translates `DateTimeOffset` comparisons server-side. The commercial outbox uses SQL filters on SQL Server and keeps SQLite client-side filtering only where EF translation is unreliable. Stuck-lease recovery and dead-letter alerting remain enabled for both providers.

## Money

Financial amounts are stored as `long` minor units (`bigint`). Do not introduce floating-point money columns.

## Graceful startup and shutdown

1. Validate database provider + production configuration (fail fast on fatal Production errors).
2. Optionally migrate (`Ecosystem:Database:ApplyMigrationsOnStartup`).
3. Seed only when explicitly allowed and never in Production demo modes.
4. Map endpoints and listen.

On SIGTERM / stop, ASP.NET Core drains in-flight requests. Background work (outbox processor, backup hosted service) should respect cancellation. Keep probe timeouts shorter than the platform drain window.

## CORS and forwarded headers

- CORS is off unless `Ecosystem:Hosting:CorsAllowedOrigins` is non-empty (browser clients calling the API directly).
- Forwarded headers honor `X-Forwarded-For` / `X-Forwarded-Proto`. Trust only configured proxy addresses on the API.
- Portal and Admin also enable forwarded headers for cookie secure / scheme correctness behind TLS terminators.

## Secrets rotation

Rotate without downtime:

1. Deploy dual-valid secrets where the stack supports it (JWT: short overlap by accepting previous key only if you add dual-key support; otherwise schedule a brief session invalidate).
2. Stripe webhook secret: update provider then API config, or accept both during cutover if your provider allows.
3. Connection strings / storage credentials: rotate provider-side first, then hosts.
4. Never commit secrets; use environment variables or a secret store. `appsettings.json` holds empty placeholders only.

After rotation, confirm `/health/ready` and a login + authenticated API call with a fresh correlation id (`X-Correlation-ID`).

## RPO / RTO (goals, not SLAs)

Configure operational **goals** per environment; they are planning targets, not contractual SLAs:

| Goal | Typical starting point | Knobs |
| --- | --- | --- |
| RPO | Azure SQL PITR window / provider retention | hosting portal + [BACKUP-RESTORE.md](./BACKUP-RESTORE.md) |
| RTO | ≤ 4h (restore + verify + cutover) | runbooks in [DISASTER-RECOVERY.md](./DISASTER-RECOVERY.md) |

Tune to business needs; measure restore drills rather than assuming defaults. Do not plan Production RPO around SQLite file-copy cadence.

## Admin: which websites use UMBFY

**Admin › Installations** lists the websites whose Hub registered with the platform: from Hub 1.2.0 on when an
administrator presses **Connect account**, before that at startup with `UMBFY:Ecosystem:Enabled`. Sites that never connect send nothing and are not listed; NuGet download counts are the only signal for them.

| Column / filter | Meaning |
| --- | --- |
| Licence | Best state among the licences that cover the site: a licence assigned to the installation, or an organisation-wide licence (no installation) of its organisation. `Licensed` (active paid), `Trial`, `Grace` (ended but in its grace period), `Expired` (ended, revoked or suspended), `No licence`. Dates win over the stored status (an `Active` licence past `ValidToUtc` is `Expired`). Rule: `InstallationLicenseEvaluator` (Application). |
| Licensed packages | Packages that usable licences (licensed, trial, grace) cover. |
| Packages | Each UMBFY package and version the Hub last reported. |
| Licence filter | One state, or **No usable licence** (`Unlicensed` = none or expired). |
| Package filter | Exact package id, e.g. `UMBFY.Umbraco.StarterKit`; combine with **No usable licence** for "sites running Starter Kit without a licence". |
| Export CSV | Every row matching the filters (up to 10,000), packages as `id@version`. Cells are quoted and formula-escaped. |

API: `GET /api/admin/v1/installations?license=&packageId=&health=&environment=&query=&skip=&take=` (operators only).

## Public support reports

`POST /api/v1/public/support-reports` takes reports from websites that are **not connected** (the editor ticked "Also
send this report to UMBFY"). Anonymous by design: no installation or organisation; the description starts with
`Source: public report …`, then `Reply to:` when the reporter gave an address, the versions and packages.

- Limits: title 3–200, description 10–6,000, ≤ 40 package entries, diagnostics ≤ 32,000 characters (sanitised with
  `DiagnosticsJsonSanitizer`), request body ≤ 64 KB, a plain e-mail address only.
- Rate limit `public-report`: 10 per hour per client IP (relaxed in Development). Behind a proxy, make sure forwarded
  headers set the client IP, or every report shares one bucket.
- Idempotent per the Hub's `clientSubmissionId`. Stored as a normal support submission, so it appears in Admin ›
  Support (organisation "—") and triggers the usual support notification.
- The reply address is personal data: handle it like any support e-mail (retention, deletion on request).

## Anonymous usage statistics

Sites whose administrator opted in (Hub › Settings) send `POST /api/v1/public/usage` at most weekly. The endpoint is
anonymous (no installation token), limited to 60 requests per hour per client IP (`public-usage` policy) and 16 KB,
and always answers `204` for a valid body. Each report upserts one `AnonymousUsageReports` row keyed by the site's
random `AnonymousId` (versions, environment type, package versions, first/last seen, report count). Nothing in it
identifies a site, an organisation or a person, and it is not linked to installations or licences.

**Admin › Usage** shows active sites over 7/30/90/365 days by package, Umbraco major version and environment
(`GET /api/admin/v1/usage?days=`, read operators). Rows are kept as aggregate data; to purge old rows delete those
with `LastSeenUtc` older than the period you keep (for example 13 months).

## Related docs

- [BACKUP-RESTORE.md](./BACKUP-RESTORE.md)
- [DISASTER-RECOVERY.md](./DISASTER-RECOVERY.md)
- [../release/HUB-V1-PRODUCTION-CHECKLIST.md](../release/HUB-V1-PRODUCTION-CHECKLIST.md)
