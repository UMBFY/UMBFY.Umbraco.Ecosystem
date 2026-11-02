# ENV-02 — Deterministic Environment Snapshot Engine

ENV-02 builds a **read-only**, deterministic representation of an Umbraco environment’s schema/configuration state.

> ENV-02 snapshots are read-only representations of Umbraco environment state. Snapshot capture does not modify the inspected environment.

## Snapshot architecture

```
Environment
    ↓
Collectors (DocumentTypes, ElementTypes, DataTypes, Templates, Dictionary, Languages, Domains)
    ↓
Normalize + sensitive-value filter
    ↓
Canonicalize (SnapshotCanonicalizer)
    ↓
Item fingerprints (SHA-256)
    ↓
EnvironmentSnapshot + state fingerprint
    ↓
Integrity validation → Persist → Backoffice / Remote GET
```

Orchestration lives in `SnapshotCaptureService`. Controllers do **not** contain collection logic.

## Snapshot schema version

| Field | Value |
| --- | --- |
| `SnapshotSchemaVersion` | `1` |

Independent of NuGet package version, Umbraco version, and remote protocol version. Later package versions use this to decide whether two snapshots can be compared safely.

## Supported item kinds (V1)

| Kind | Source |
| --- | --- |
| DocumentType | `IContentTypeService` (non-element) |
| ElementType | `IContentTypeService` (element) |
| Composition | Owner ↔ composition pairs |
| DataType | `IDataTypeService` (configuration filtered) |
| Template | `ITemplateService` |
| DictionaryItem | `IDictionaryItemService` |
| Language | `ILanguageService` |
| Domain | `IDomainService` |

Nested configuration (property groups, properties, compositions, translations) is included in each item’s canonical payload.

**Not in ENV-02:** Content, Media, comparison, drift, promotion, rollback.

## Identity strategy

### Strong identity (`StableKey`)

Prefer Umbraco entity `Key` (GUID):

```
{kind}:{key:D}
```

Example: `documenttype:11111111-1111-1111-1111-111111111111`

Compositions use an explicit pair identity:

```
composition:{ownerKey:D}:{compositionKey:D}
```

Domains without a usable Key fall back to a deterministic GUID derived from domain name + language + root content id.

### Logical identity candidates (`LogicalAlias`)

Aliases/names are stored as **candidates** only (e.g. document type alias, language ISO code). ENV-03 may use them to distinguish:

- strong identity match
- logical identity candidate (same alias, different keys across independently created environments)
- genuinely different items

Aliases are **never** silently treated as universally authoritative across environments.

### Remote environment identity

Before accepting a remote snapshot:

1. verify remote identity
2. verify protocol compatibility
3. verify snapshot schema compatibility
4. validate item + snapshot fingerprints

A snapshot from an unexpected environment is rejected (`IdentityMismatch` / `SnapshotIntegrityFailure`).

## Canonicalization

Central implementation: `SnapshotCanonicalizer`.

| Rule | Behavior |
| --- | --- |
| Object properties | Sorted deterministically (ordinal) |
| Arrays with identity/sortOrder | Sorted by numeric `sortOrder` then alias/key when listed in sort keys |
| Semantic order arrays | Reserved set (empty in V1); order preserved when listed |
| Nulls | Consistent JSON `null` |
| Booleans / numbers | Stable System.Text.Json representation |
| Culture | Invariant for date normalization |
| Encoding | UTF-8; no indented JSON |

Collectors must not invent alternate serialization rules.

## Fingerprints

Algorithm: **SHA-256** hex (lowercase).

**Item fingerprint**

```
SHA256(schemaVersion + '\n' + Kind + '\n' + Identity + '\n' + CanonicalData)
```

**Snapshot state fingerprint**

```
SHA256(schemaVersion + '\n' + ordered(kind|stableKey|itemFingerprint)…)
```

Items are ordered by `Kind` then `StableKey` (ordinal).

**Excluded from state fingerprints**

- Snapshot ID
- Captured timestamp
- Runtime object hashes / `.GetHashCode()`
- Local DB integer IDs (not included in canonical payloads)

Two snapshots taken one minute apart against unchanged state must produce the same `StateFingerprint`.

## Capture states

`Pending` → `Collecting` → `Completed` | `Failed` | `Cancelled`

- Required collector failure → snapshot `Failed` (not saved as successful)
- Cancellation → `Cancelled` (never becomes latest successful)
- Concurrent capture for the same environment → `AlreadyRunning` / HTTP 409

## Persistence

Migration: `environment-manager-snapshots-v3`

| Table | Purpose |
| --- | --- |
| `umbfyEnvironmentManagerSnapshots` | Metadata, status, state fingerprint, versions, timings |
| `umbfyEnvironmentManagerSnapshotItems` | Items belonging to a snapshot (canonical data + fingerprints) |

Retention: `SnapshotRetentionCount` (default 20). `0` disables pruning. Latest successful snapshot is always retained among the kept set. No automatic destructive pruning beyond that configured window.

ENV-01 upgrade path: additive migration after `environment-manager-connectivity-v2`.

## Remote snapshot flow

```
GET umbraco/umbfy/environment-manager/v1/snapshot
```

Auth: `X-UMBFY-EM-ApiKey` or `Authorization: Bearer`. Returns normalized snapshot contract only.

Client: `IRemoteEnvironmentClient.GetSnapshotAsync` — timeout, cancellation, schema validation, safe deserialization.

## Integrity validation

`SnapshotIntegrityValidator` checks:

- snapshot schema version
- item count / required fields
- recomputed item fingerprints
- recomputed snapshot fingerprint
- remote environment identity

Failures surface as `SnapshotIntegrityFailure` (or identity/schema codes). Corrupted snapshots are not used as successful complete state.

## Sensitive-value filtering

Central: `ISensitiveConfigurationFilter` / `SensitiveConfigurationFilter`.

Redacts configuration keys resembling: `password`, `secret`, `apiKey`, `accessToken`, `clientSecret`, `connectionString`, and related fragments.

**Limitation:** custom editor keys that do not resemble known secret names may not be redacted; the filter is extensible. Security wins when a value is genuinely secret — over-redaction is preferred to leaking credentials.

## Capabilities

Local install advertises:

`Identity`, `Health`, `CapabilityDiscovery`, `Snapshot`

Does **not** advertise: Compare, Drift, Promotion, Rollback.

## Management API

| Method | Route | Meaning |
| --- | --- | --- |
| POST | `…/environments/{id}/snapshots` | Capture read-only snapshot |
| GET | `…/environments/{id}/snapshots` | History (paged) |
| GET | `…/environments/{id}/snapshots/latest` | Latest successful |
| GET | `…/environments/{id}/snapshots/{snapshotId}` | Detail (`includeCanonicalData`) |

Authorization: backoffice user required.

## Backoffice

For healthy/compatible environments:

- Capture Snapshot
- Latest status, time, item count, abbreviated fingerprint, Umbraco/schema versions
- Snapshot history
- Snapshot detail with kind filter

No comparison UI in ENV-02.

## Performance

Collectors load entity sets via Umbraco services (`GetAll` / `GetAllAsync`) rather than per-item N+1 loops where possible. Structured logging records collector duration and item counts. Snapshot metadata includes `CollectorDurationsMs`.

## Known limitations

- Content/Media not collected
- Cross-environment logical matching deferred to ENV-03 (candidates only)
- Domain Key fallback is deterministic but installation-specific when Umbraco Key is empty
- Sensitive filter is pattern-based, not editor-schema-aware
- Retention pruning only considers successful snapshots’ count window

## ENV-02.1 — Runtime validation host & live snapshot proof

ENV-02.1 is **not** a new feature phase. It removes the previous `RuntimeLevel.Install` blocker and proves ENV-02 against a real Umbraco host.

### Root cause of prior Install state

| Symptom | Root cause |
| --- | --- |
| `RuntimeLevel.Install` | `Umbraco:CMS:Unattended:InstallUnattended` remained `false` (committed appsettings), with no unattended admin/telemetry/database bootstrap via environment variables |

Committed appsettings keep `InstallUnattended: false`. Disposable validation hosts inject unattended install + SQLite (or SQL Server when configured) through environment variables / `Run-ValidationHost.ps1 -Unattended`.

### Provider choice

| Provider | Role |
| --- | --- |
| **SQLite** | Authoritative disposable live-validation fixture for local/CI host proof (unattended install reaches `RuntimeLevel.Run`) |
| **SQL Server** | Existing `ecosystem-sqlserver` CI persistence path — unchanged |

### Automation

```text
pwsh ./scripts/Validate-EnvironmentManager-Live.ps1 -Channel 18
```

Flow: provision Host A (`validation-source`) → wait for `RuntimeLevel.Run` → seed real schema via Umbraco services → Snapshot A/B → assert A==B → mutate `env02Article.title` mandatory false→true → Snapshot C → assert A!=C → optional Host B (`validation-target`) remote snapshot + identity mismatch + integrity tamper → cleanup.

Live-validation HTTP surface (enabled only when `UMBFY:EnvironmentManager:LiveValidation:Enabled=true`):

`umbraco/umbfy/environment-manager/v1/live-validation/*`

Authenticated with the remote API key. Local seed/mutation never exposes remote mutation endpoints.

## Non-goals

Comparison engine, drift detection, dependency graph, promotion, remote mutation, schema/content/media deployment, rollback.
