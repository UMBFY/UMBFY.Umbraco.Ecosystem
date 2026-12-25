# Backup / recovery note (M3.6 apply rows)

- Package tables `umbfyContentStudioApply` / `umbfyContentStudioApplyItem` hold before/after values for the OD-07
  revert window. Include them in site backups with other Umbraco databases.
- If a draft save succeeds but package bookkeeping fails (`BookkeepingIncomplete`), treat the Umbraco document draft
  as authoritative; re-run retention/audit diagnostics rather than re-applying blindly.
- Purging expired values keeps hashes/metadata; restoring a DB backup from inside the retention window restores
  revertability.
- Rolling back the package without restoring apply tables loses revert data for already-applied drafts (content itself
  remains in Umbraco version history).
