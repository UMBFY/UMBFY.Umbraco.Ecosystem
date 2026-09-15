# Ecosystem backup and restore

Guidance for protecting Ecosystem persistence. See also [PRODUCTION-OPERATIONS.md](./PRODUCTION-OPERATIONS.md).

## Providers

| Engine | Backup approach |
| --- | --- |
| **SQLite** (dev / small single-node) | In-process **file-copy** via `SqliteDatabaseBackupService` into `Ecosystem:Hosting:BackupDirectory` (default `Data/backups`) |
| **SQL Server** | Provider-native (Automated backups, PITR, geo-redundant storage). Do not rely on the SQLite file-copy path. |
| **PostgreSQL** | Provider-native (`pg_dump`, managed backups, PITR). Same rule: no SQLite file-copy. |

The hosted SQLite backup service skips non-SQLite connection strings and emits an operational alert / log that provider backups are required.

## SQLite file-copy service

- Schedule: `DatabaseBackupHostedService` (background).
- Retention: `Ecosystem:Hosting:BackupRetentionDays` (default `14`).
- After a successful copy, optional restore verification opens the backup in isolation and counts core tables (organizations, users, subscriptions, entitlements, licenses, invoices, releases, audit).
- Store backup files on a volume that is **not** the only copy of production data (object storage or off-host sync).

## Isolated restore verification

Always verify before cutover:

1. Copy the chosen backup to a **non-production** path or container.
2. Point a throwaway API instance at that file (or restored SQL database).
3. Confirm startup validation + `/health/ready`.
4. Spot-check row counts / Admin finance and Portal org login against expectations.
5. Only then promote the restored database to the production connection string.

Never restore directly over the live file while the API is writing.

## Retention

- Keep at least one verified daily copy within the RPO goal window.
- Prune local SQLite copies per `BackupRetentionDays`; retain longer off-host archives as required by policy.
- For managed SQL, use the provider retention + PITR window as the source of truth.

## Encryption and access

- Prefer volume / bucket encryption at rest (platform default or CMEK).
- Restrict OS and IAM principals that can read backup paths; Portal and Admin hosts should not mount production backup volumes.
- Encrypt backups in transit when copying off-host (TLS / provider HTTPS APIs).
- Treat backups as production data: same access logging and secret-handling rules.
- After a restore drill, scrub temporary verify environments and revoke temporary credentials.
