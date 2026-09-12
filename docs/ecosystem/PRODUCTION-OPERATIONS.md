# Ecosystem production operations

Operational guide for the three Ecosystem hosts: **API**, **Customer Portal**, and **Admin Portal**.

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
| API | Process up | DB + critical config (+ outbox store) |
| Portal | Process up | `Portal:ApiBaseUrl` set **and** API `/health/live` reachable |
| Admin | Process up | `Admin:ApiBaseUrl` set **and** API `/health/live` reachable |

**Policy:** Portal and Admin stay **LIVE** when the API is down, but report **NOT READY** (HTTP 503). Load balancers should use `live` for process restarts and `ready` for traffic admission.

Anonymous access is required on health endpoints (hosts use an authenticated fallback policy).

Smoke check: `scripts/ecosystem-smoke-health.sh`.

## Configuration validation

Production startup on the API runs `ProductionStartupValidator`:

- **Required (fatal in Production):** connection string (non-dev SQLite), Portal/Admin JWT signing keys, public HTTPS origins, Stripe secrets when commerce is enabled with Stripe, demo seeds disabled.
- **Degraded (non-fatal):** missing email provider, commerce disabled, Development email in Production.

Portal/Admin reject localhost `ApiBaseUrl` at startup when `ASPNETCORE_ENVIRONMENT=Production`.

## Migrations

Controlled by `Ecosystem:Hosting:ApplyMigrationsOnStartup` (default `true`).

- **Enabled:** API applies EF migrations before accepting ready traffic.
- **Disabled:** operate an external migrate step in the deploy pipeline; API still requires a connectable database at startup.

Prefer disabling startup migrate for blue/green or multi-instance rollouts where only one job should migrate.

## Graceful startup and shutdown

1. Validate configuration (fail fast on fatal Production errors).
2. Optionally migrate.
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
| RPO | ≤ 24h (SQLite file backup cadence) | backup schedule / provider PITR |
| RTO | ≤ 4h (restore + verify + cutover) | runbooks in [DISASTER-RECOVERY.md](./DISASTER-RECOVERY.md), [BACKUP-RESTORE.md](./BACKUP-RESTORE.md) |

Tune to business needs; measure restore drills rather than assuming defaults.
