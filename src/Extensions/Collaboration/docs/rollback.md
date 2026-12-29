# Rollback

V2 has durable discussion, task, notification, preference, reservation and optional activity-history data. A package rollback is not a database migration reversal.

## Before upgrade

Back up the site's database, configuration and deployed binaries/static assets together. Rehearse install, upgrade, restart and recovery on an isolated staging copy. Agree a maintenance window and expected recovery point.

## Package rollback or removal

1. Stop all site nodes and background workers to avoid mixed versions writing the same database.
2. Restore the previously known-good package reference and compatible dependencies (or remove Collaboration using `dotnet remove package UMBFY.Umbraco.Collaboration`).
3. Clean, restore, build and deploy consistent binaries/assets to every node. Clear stale build output where needed.
4. If the older version cannot use the migrated schema, keep the site stopped and follow the database recovery procedure below. Do not assume downgrades are tested or supported.
5. Restart and verify native content save/publish, authentication, permissions, site health and expected Collaboration assets/availability.

## Database recovery

Uninstalling does not remove durable Collaboration data. Do not manually drop Collaboration tables, reverse migrations or edit Umbraco migration state. If a migration or data problem requires full rollback, obtain the operator's approval to restore the matching pre-upgrade database, configuration and deployment together. This may lose all changes made since the backup, including native Umbraco edits; preserve a post-failure backup first and follow the site's recovery policy. V2-to-V1 schema downgrade without database restoration is not certified by the upgrade tests.

## Configuration and Redis

Leave unused configuration in place if needed for recovery. Remove Collaboration configuration/connection strings only if no other component uses them. Presence is ephemeral; keys expire. Never flush a shared Redis database. If necessary, have an operator inspect and remove only the verified Collaboration namespace after all nodes are stopped.

See [upgrade](upgrade.md) and [uninstall](uninstall.md).
