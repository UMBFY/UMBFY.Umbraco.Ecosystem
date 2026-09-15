# Ecosystem backup and restore

## Provider modes

| Provider | Backup mode | App responsibility |
|---|---|---|
| SQLite | Local development | Optional file-copy via `IDatabaseBackupService` |
| SQL Server / Azure SQL | Managed | Observe/report readiness only — **no database file copy** |

## SQLite (dev/test)

- Creates timestamped copies under `Ecosystem:Database:SqliteBackupDirectory`
- Retention: `SqliteBackupRetentionDays`
- Verification opens a backup copy and checks connectivity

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
