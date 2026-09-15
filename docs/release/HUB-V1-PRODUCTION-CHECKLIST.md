# HUB-V1 production configuration checklist

Use this before promoting traffic. Store secrets in a secret manager or environment variables — **never** commit values into this document.

## Public URLs

- [ ] Ecosystem API public HTTPS base URL
- [ ] Customer Portal public HTTPS base URL (`Ecosystem:Hosting:PublicPortalBaseUrl` / Portal origin)
- [ ] Admin Portal public HTTPS base URL
- [ ] DNS / TLS certificates valid
- [ ] Reverse proxy trusted addresses configured (`Ecosystem:Hosting:TrustedProxyAddresses`)

## Database

- [ ] Production connection string (non-dev SQLite unless intentionally single-node SQLite)
- [ ] Migration strategy chosen (`ApplyMigrationsOnStartup` vs pipeline migrate job)
- [ ] Backup destination configured (SQLite directory or provider-native backups)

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

- [ ] Backup schedule verified
- [ ] Off-host retention configured
- [ ] Isolated restore drill completed and recorded
- [ ] RPO/RTO goals documented for the hosting team

## Smoke

- [ ] `scripts/ecosystem-smoke-health.sh` against production bases (live + ready only; no charge/refund)
