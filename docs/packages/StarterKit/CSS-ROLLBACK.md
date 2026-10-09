# CSS rollback

`ThemeAssetRecoveryService.RollbackAssetsAsync`:

1. Prefer existing revision manifest + immutable asset
2. Otherwise rebuild safely before activation
3. Switch active pointer
4. Notify invalidation
5. Never delete the previously active asset during rollback

If rebuild fails, the last-known-good active pointer is preserved.
