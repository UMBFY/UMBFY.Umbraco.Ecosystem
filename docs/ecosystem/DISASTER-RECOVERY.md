# Ecosystem disaster recovery

## Scope

The Ecosystem database stores UMBFY platform data only (users, orgs, installations, catalog, subscriptions, billing, entitlements, licenses, releases, support, notifications, audit, outbox/jobs).

Customer Umbraco content databases are **out of scope** and remain separate.

## Production RPO / RTO posture

| Item | Policy |
|---|---|
| Production DB | SQL Server / Azure SQL |
| Primary backup | Hosting-managed (Azure SQL automatic backups / PITR preferred) |
| App file-copy backups | Not used in Production |
| Migration deploy | Prefer explicit deploy migrate step |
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
2. Point the API at the restored database.
3. Run migrations only if restoring an older schema (upgrade path).
4. Validate readiness + representative writes.

### C) Application-tested restore rehearsal

CI / Testcontainers may:

```text
BACKUP DATABASE → RESTORE DATABASE → assert rows preserved
```

This validates **application-tested restore**, not Azure PITR.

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
