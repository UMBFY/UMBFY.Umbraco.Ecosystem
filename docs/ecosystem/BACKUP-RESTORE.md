# Ecosystem backup and restore

Guidance for protecting Ecosystem persistence. See also [PRODUCTION-OPERATIONS.md](./PRODUCTION-OPERATIONS.md).

## Provider modes

| Provider | Backup mode | App responsibility |
|---|---|---|
| SQLite | Local development | Optional file-copy via `IDatabaseBackupService` / `SqliteDatabaseBackupService` |
| SQL Server / Azure SQL | Managed | Observe/report readiness only — **no database file copy** |

**Production requires SQL Server / Azure SQL.** SQLite file-copy backups are for development and small single-node test hosts only.

## SQLite (dev/test)

- Creates timestamped copies under `Ecosystem:Database:SqliteBackupDirectory` (default `Data/backups`)
- Retention: `Ecosystem:Database:SqliteBackupRetentionDays` (default `14`)
- Schedule: `DatabaseBackupHostedService` (background) when the provider supports app-initiated backups
- Verification opens a backup copy / connectivity check via `VerifyConfigurationAsync`
- Store backup files on a volume that is **not** the only copy of important data

Not for Production.

## SQL Server / Azure SQL (Production)

Use platform-native backups:

### Azure SQL

- Automatic backups
- Point-in-time restore (PITR)
- Retention / LTR / geo-redundancy as chosen in the Azure portal

The application reports:

- Backup mode = Managed
- PITR supported = true (hosting-managed)
- Last configuration verification (connectivity smoke check)

The application does **not** implement Azure PITR. Do not claim Azure PITR was validated unless it was executed in the hosting portal / Azure tooling.

### SQL Server (self-hosted / container)

Use native `BACKUP DATABASE` / `RESTORE DATABASE` (or your DBA automation).

CI/application tests may rehearse backup/restore against a SQL Server container. That proves **application-tested restore**, which is distinct from **hosting-managed PITR**.

Admin “Run backup” on SQL Server returns a managed-backup message (no unsafe file copy).

## Isolated restore verification

Always verify before cutover:

1. Restore to a **non-production** database / path or container.
2. Point a throwaway API instance at that database with `Ecosystem:Database:Provider=SqlServer` (or SQLite file for local drills).
3. Confirm startup validation + `/health/ready`.
4. Spot-check row counts / Admin finance and Portal org login against expectations.
5. Only then promote the restored database to the production connection string.

Never restore directly over the live database while the API is writing.

## Retention

- Keep at least one verified daily copy within the RPO goal window.
- Prune local SQLite copies per `SqliteBackupRetentionDays`; retain longer off-host archives as required by policy.
- For managed SQL, use the provider retention + PITR window as the source of truth.

## Encryption and access

- Prefer volume / bucket encryption at rest (platform default or CMEK).
- Restrict OS and IAM principals that can read backup paths; Portal and Admin hosts should not mount production backup volumes.
- Encrypt backups in transit when copying off-host (TLS / provider HTTPS APIs).
- Treat backups as production data: same access logging and secret-handling rules.
- After a restore drill, scrub temporary verify environments and revoke temporary credentials.

## Admin Operations visibility

Admin Operations shows provider-aware status, for example:

```text
Database provider     SqlServer
Database status       Healthy
Backup mode           Managed
PITR                  Configured (hosting-managed)
Last restore verify   …
```

For SQLite development:

```text
Database provider     Sqlite
Backup mode           LocalDevelopment
```

Never display connection secrets.
