# Runbook: restore

## How to detect

- Planned DR drill, or production data loss / unrecoverable DB.

## Where to inspect

1. Backup inventory + last isolated verify results ([BACKUP-RESTORE.md](../ecosystem/BACKUP-RESTORE.md)).
2. Target isolated connection string / file path.
3. Schema migration version vs backup vintage.

## Safe action

1. Restore into an **isolated** database/file — never over a live writer.
2. Start throwaway API against restore target; confirm `/health/ready`.
3. Integrity spot-check: organizations, memberships, subscriptions, invoices, entitlements, licenses, releases, support, audit.
4. Only after verify, promote connection string / cut DNS per change window.
5. Rotate credentials that may have lived only on the failed host.

## When to escalate

- Schema mismatch / migration failure on restore.
- Integrity checks fail (orphan licenses, invalid invoice totals).
- Cutover window missed with partial promote.
