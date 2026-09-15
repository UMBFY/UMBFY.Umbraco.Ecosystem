# Runbook: backup failure

## How to detect

- Admin backup status stale / failed verify.
- Operational alerts from `DatabaseBackupHostedService` / backup service.
- Missing files in backup directory or provider backup job failed.

## Where to inspect

1. Admin → Operations → Backups (status / last verify).
2. Host disk / object storage permissions for `BackupDirectory`.
3. Connection string engine (SQLite file-copy vs managed SQL provider backups).

## Safe action

1. For SQLite: free disk, fix permissions, run backup + verify via Admin ops.
2. For SQL Server/Postgres: repair **provider-native** backup — do not expect SQLite file-copy.
3. Confirm off-host copy exists; do not treat local-only copies as sole recovery.
4. Record last known good backup timestamp.

## When to escalate

- No verified backup within RPO window.
- Verify fails on latest backup (integrity).
- Production writing to ephemeral storage without off-host sync.
