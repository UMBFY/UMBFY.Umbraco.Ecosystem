# HUB V1 production checklist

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
- [ ] Startup migration policy explicit (`ApplyMigrationsOnStartup=false` preferred for multi-instance)
- [ ] Backup mode = Managed (Azure SQL PITR / native SQL backups) — no app file copy
- [ ] Admin Operations shows provider + backup mode truthfully
- [ ] `/health/ready` validates connectivity + schema + outbox access without leaking DB names
- [ ] CI runs a real SQL Server persistence suite (Testcontainers or service container)
- [ ] SQLite remains for development/fast tests only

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
