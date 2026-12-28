# Asset storage

## Local provider

`LocalFileAssetStorageProvider` writes under `UMBFY:StarterKit:AssetStorageRoot` with:

- Path normalization + traversal rejection
- Allowed extensions: `.css`, `.json`
- Atomic temp-file write + rename
- Idempotent identical writes
- Read-after-write verification
- SHA-256 integrity checks

Generated assets are separate from NuGet `wwwroot` static web assets.

## Shared / cloud contracts

`ISharedAssetStorageProvider` advertises capabilities (`ImmutableWrite`, `Read`, `Exists`, `Metadata`, `IntegrityVerification`, `ControlledDelete`, `PublicUrlResolution`).

Azure Blob / S3-compatible providers are intentionally not required for local/CI. Load-balanced production hosts must configure a shared store (or equivalent replication); local disks are not assumed shared across nodes.
