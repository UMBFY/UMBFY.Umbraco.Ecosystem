# HUB V1 production checklist

Use this before promoting traffic. Store secrets in a secret manager or environment variables — **never** commit values into this document.

## Database (DB-01)

- [ ] `Ecosystem:Database:Provider=SqlServer` in Production
- [ ] `ConnectionStrings:Default` supplied via secret store (not committed)
- [ ] Production rejects SQLite / file fallback / LocalDB / `Encrypt=False`
- [ ] SQL Server EF provider package aligned with repo EF Core version
- [ ] Fresh SQL Server migrations applied successfully
- [ ] Upgrade migration path validated (prior schema → current)
- [ ] Money stored as minor-unit `bigint` (no inferred decimal defaults)
- [ ] DateTimeOffset hot paths (outbox) verified server-side on SQL Server
- [ ] Unique constraints / bounded strings reviewed for SQL Server
- [ ] Transient retry (`EnableRetryOnFailure`) configured with bounds
- [ ] Startup migration policy explicit (`Ecosystem:Database:ApplyMigrationsOnStartup=false` preferred for multi-instance)
- [ ] Backup mode = Managed (Azure SQL PITR / native SQL backups) — no app file copy
- [ ] Admin Operations shows provider + backup mode truthfully
- [ ] `/health/ready` validates connectivity + schema + outbox access without leaking DB names
- [ ] CI runs a real SQL Server persistence suite (Testcontainers or service container)
- [ ] SQLite remains for development/fast tests only

## Public URLs

- [ ] Ecosystem API public HTTPS base URL
- [ ] Customer Portal public HTTPS base URL (`Ecosystem:Hosting:PublicPortalOrigin` / Portal origin)
- [ ] Admin Portal public HTTPS base URL
- [ ] DNS / TLS certificates valid
- [ ] Reverse proxy trusted addresses configured (`Ecosystem:Hosting:TrustedProxyAddresses`)

## Auth / session

- [ ] Portal JWT signing key (≥32 chars, non-demo) — env only
- [ ] Admin JWT signing key (≥32 chars, non-demo, distinct from Portal) — env only
- [ ] Cookie Secure / SameSite validated behind TLS terminator
- [ ] Demo operator / demo customer seeds **disabled**

## Payments (Stripe Live)

- [ ] `Ecosystem:Commerce:Provider` = Stripe (not Test)
- [ ] Stripe **Live** secret key (not `sk_test_`) — env only
- [ ] Stripe webhook signing secret — env only
- [ ] Webhook endpoint registered to production API `/api/ecosystem/v1/payments/webhook`
- [ ] Test vs Live product/price mappings isolated

## License signing

- [ ] Production license signing keys provisioned — env/secret store only
- [ ] Public verification material available to Hub installations
- [ ] Dev signing keys not deployed

## Email

- [ ] Production email provider configured (not Development)
- [ ] Sender domain verified (SPF/DKIM/DMARC as required by provider)
- [ ] Bounce/complaint monitoring destination noted

## CORS / security headers

- [ ] `Ecosystem:Hosting:CorsAllowedOrigins` explicit (empty = CORS off)
- [ ] HSTS / security headers confirmed on Portal and Admin
- [ ] Rate limits enabled for auth endpoints

## Observability

- [ ] Structured logs sink configured
- [ ] Metrics scrape / export destination
- [ ] Alert destination (email/webhook/ops channel) for `IOperationalAlertSink`
- [ ] Correlation ID forwarding through proxy

## Backup / restore

- [ ] Managed SQL backup / PITR schedule verified in hosting portal
- [ ] Off-host retention configured
- [ ] Isolated restore drill completed and recorded
- [ ] RPO/RTO goals documented for the hosting team

## Smoke

- [ ] `scripts/ecosystem-smoke-health.sh` against production bases (live + ready only; no charge/refund)

## Release gate distinction

```text
Automated lightweight tests:     SQLite
Production database validation:  SQL Server
Environment validated:           SQL Server-compatible production-like environment
```

HUB-12 must not claim SQLite-only production proof after DB-01.

## Related docs

- [../ecosystem/PRODUCTION-OPERATIONS.md](../ecosystem/PRODUCTION-OPERATIONS.md)
- [../ecosystem/BACKUP-RESTORE.md](../ecosystem/BACKUP-RESTORE.md)
- [../ecosystem/DISASTER-RECOVERY.md](../ecosystem/DISASTER-RECOVERY.md)
