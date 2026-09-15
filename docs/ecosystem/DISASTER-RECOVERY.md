# Ecosystem disaster recovery

Expected behavior for failure scenarios. Pair with [PRODUCTION-OPERATIONS.md](./PRODUCTION-OPERATIONS.md) and [BACKUP-RESTORE.md](./BACKUP-RESTORE.md).

## Scope

The Ecosystem database stores UMBFY platform data only (users, orgs, installations, catalog, subscriptions, billing, entitlements, licenses, releases, support, notifications, audit, outbox/jobs).

Customer Umbraco content databases are **out of scope** and remain separate.

## Production RPO / RTO posture

| Item | Policy |
|---|---|
| Production DB | SQL Server / Azure SQL |
| Primary backup | Hosting-managed (Azure SQL automatic backups / PITR preferred) |
| App file-copy backups | Not used in Production |
| Migration deploy | Prefer explicit deploy migrate step (`Ecosystem:Database:ApplyMigrationsOnStartup=false`) |
| Secrets | Connection strings only via secret store / env |

## Recovery paths

### A) Azure SQL PITR (preferred hosted)

1. Identify restore point in Azure portal / CLI.
2. Restore to a new database name (or geo-restore if configured).
3. Update `ConnectionStrings:Default` secret.
4. Run readiness checks (`/health/ready`).
5. Confirm Admin Operations database status + smoke commercial/outbox paths.

This path is **hosting-managed PITR**. Record evidence in the release gate when executed.

### B) SQL Server native restore (self-hosted)

1. Restore from verified `.bak` (or availability-group failover).
2. Point the API at the restored database with `Provider=SqlServer`.
3. Run migrations only if restoring an older schema (upgrade path).
4. Validate readiness + representative writes.

### C) Application-tested restore rehearsal

CI / Testcontainers may:

```text
BACKUP DATABASE → RESTORE DATABASE → assert rows preserved
```

This validates **application-tested restore**, not Azure PITR.

## Scenario A — Database unavailable

**Symptoms:** API `/health/live` = 200; `/health/ready` = 503 (`db` unhealthy). Portal/Admin `/health/ready` = 503 once they cannot reach a ready API (or while API live probe still passes, UI calls fail).

**Expected:** Process stays up for diagnosis. Authenticated API routes fail with dependency errors. Outbox and backup jobs alert; do not silently drop durable work. Restore from last verified backup or failover to provider replica, then confirm ready probes.

## Scenario B — Ecosystem API process down

**Symptoms:** Portal and Admin `/health/live` = 200; `/health/ready` = 503 (`api_unreachable`). API probes fail at the load balancer.

**Expected:** UIs remain reachable for static/shell pages and show API errors on data calls. Do **not** recycle Portal/Admin solely because the API is down (deliberate LIVE ≠ READY policy). Restore API first; ready probes recover when API `/health/live` answers.

## Scenario C — Payment provider outage (Stripe / commerce)

**Symptoms:** API remains LIVE and typically READY (provider availability is not a readiness gate). Checkout, webhooks, and dunning degrade; operational alerts fire for webhook/outbox failures.

**Expected:** Existing entitlements continue to authorize from local state. New paid checkouts fail closed. Outbox retries with backoff; stuck messages surface in Admin ops. When the provider recovers, replay/reconcile rather than manual entitlement edits unless finance-approved.

## Scenario D — Email / notification provider outage

**Symptoms:** Startup may mark email **degraded**; API stays ready. Verification, password reset, and dunning emails fail or queue.

**Expected:** Auth that depends on email delivery is impaired but the API does not take itself out of rotation. Alerts notify operators; prefer fixing the provider over disabling auth. Record undelivered messages for replay if the email sink supports it.

## Scenario E — Bad Production configuration or secret

**Symptoms:** API (or Portal/Admin) **fails startup** when Production validation rejects missing/demo JWT keys, localhost public origins, Test payment provider with commerce enabled, localhost `ApiBaseUrl`, demo seeds, or SQLite / LocalDB / `Encrypt=False` database configuration.

**Expected:** No half-ready traffic. Fix configuration via secret store / env, redeploy. Prefer fail-closed over serving with development secrets.

## Scenario F — License signing unavailable

**Symptoms:** Assignment/outbox license issuance fails; Hub reports license status temporarily unavailable (or cached/offline policy if explicitly configured). API may remain READY depending on whether signing is gated as critical at startup.

**Expected:** Hub must **not** claim Active when status cannot be verified unless an explicit offline cache policy permits it. Restore signing material from the secret store; retry dead-lettered license outbox work; re-check Hub after successful issuance.

## Scenario G — Mid-job process restart

**Symptoms:** API/container recycled during license issuance, notification delivery, billing reconciliation, refund, or update processing.

**Expected:** Durable outbox / processed-event tables resume work. Side-effects remain idempotent (no duplicate entitlements, refunds, or notification spam). Dead-letters surface in Admin ops if retries exhaust.

## Scenario H — Host or region loss (full stack)

**Symptoms:** All probes fail for the affected region.

**Expected:**

1. Stand up replacement hosts (API, Portal, Admin) from the same container images / Release publish artifacts.
2. Restore database per [BACKUP-RESTORE.md](./BACKUP-RESTORE.md) into an isolated verify environment first (**SQL Server** for Production).
3. Point DNS / load balancer after `/health/ready` succeeds on API, then Portal/Admin.
4. Rotate any credentials that may have resided only on the lost host.
5. Run `scripts/ecosystem-smoke-health.sh` against the new bases and spot-check login + one write path.

Document actual RPO/RTO achieved in the incident record; treat configured RPO/RTO as goals, not SLAs.

## Failover checklist

1. Freeze writes if needed.
2. Restore / failover database.
3. Rotate connection secret if required.
4. Start API with `Provider=SqlServer`.
5. Confirm health, auth, checkout/outbox, Admin Operations DB panel.
6. Record incident timeline + restore evidence.

## Related

- [PRODUCTION-OPERATIONS.md](./PRODUCTION-OPERATIONS.md)
- [BACKUP-RESTORE.md](./BACKUP-RESTORE.md)
