# ENV-03 — Environment Comparison & Difference Engine

ENV-03 adds a deterministic, explainable, **read-only** comparison engine that answers:

> What is different between these two Umbraco environments?

It does **not** deploy, sync, promote, or mutate either environment.

## Direction

Comparison is always **Source → Target**.

Given Source = DEV and Target = STAGING:

| State | Meaning |
| --- | --- |
| Added | Exists in Source, missing in Target |
| Removed | Exists in Target, missing in Source |
| Modified | Same logical item on both sides; fingerprints differ |
| Unchanged | Same logical item; fingerprints match |
| Conflict | Identity cannot be resolved safely (ambiguous candidates) |
| Unknown | Classification unsafe due to incomplete/unsupported input |

Reversing Source/Target reverses the meaning of Added and Removed.

## Architecture

```text
Umbraco → Snapshot → Comparison Engine → Differences
```

The comparison engine compares `EnvironmentSnapshot → EnvironmentSnapshot` only.
It never queries Umbraco services, remote HTTP clients, or NPoco directly.

Orchestration (`EnvironmentComparisonService`) resolves which snapshots to use
(latest successful or explicit IDs), then persists the result.

## Matching hierarchy

1. **Strong identity** — same `StableKey` within the same `SnapshotItemKind`
2. **Logical identity** — type-aware alias/path/parent signals (never Name alone)
3. **Conflict** — multiple or contradictory candidates
4. **Unmatched** — Added / Removed

Rules:

- No fuzzy matching or string similarity
- Never match across kinds (DocumentType `article` ≠ ElementType `article`)
- Parent-aware for dictionary items (`settings/title` ≠ `homepage/title`)
- Logical matches report `MatchConfidence = Logical` (never silently Strong)

## Field-level diff

For Modified items, `CanonicalFieldDiffer` walks ENV-02 canonical JSON:

- Scalar Added / Removed / Changed
- Nested object paths (`properties[title].mandatory`)
- Collection identity by `alias` (preferred) / `key` / `isoCode` / … (not raw index noise);
  alias-first matching keeps cross-environment property-group GUID differences from hiding nested fields
- Explicit `__order` when order itself is semantic

Unchanged fingerprint matches skip field diffs.

## Comparison fingerprint

`ComparisonSchemaVersion = 1`

Fingerprint is SHA-256 over:

- comparison schema version
- source snapshot fingerprint
- target snapshot fingerprint
- deterministic ordered differences (states, identities, field diffs)

Comparison ID and CreatedUtc are excluded.

## Persistence

Migration: `environment-manager-comparisons-v4`

Tables:

- `umbfyEnvironmentManagerComparisons`
- `umbfyEnvironmentManagerComparisonDifferences`

Supports history, detail, latest pair lookup, snapshot references, summary counts,
and comparison fingerprint. Snapshots referenced by comparisons are protected from
retention deletion.

## Management API

- `POST /comparisons`
- `GET /comparisons`
- `GET /comparisons/{id}?state=&kind=&search=&skip=&take=`
- `POST /environments/{sourceId}/compare/{targetId}` (latest successful convenience)

## Backoffice

Compare view: Source/Target selectors, snapshot freshness, summary chips,
state/kind/search filters, kind-aware difference list, field detail drawer,
high-visibility conflict panel. No Deploy/Sync/Push/Apply actions.

## Capabilities

Advertised:

```text
Identity, Health, CapabilityDiscovery, Snapshot, Compare
```

## Safety

- Sanitized canonical snapshot data only
- Secrets never re-read for diffs
- Remote mutation remains denied (`DenyRemoteMutationGateway`)

> ENV-03 comparison is read-only. It reports differences but cannot modify either environment.

## Performance

Indexes by strong identity, kind, and logical identity.
Target behavior is O(n)/O(n log n). Synthetic tests cover 100 / 1,000 / 10,000 items.

## Known limitations

- No drift monitoring, dependency graph, impact scoring, or promotion planning
- Conflict resolution is never automatic
- Historical same-environment comparison is available via explicit snapshot IDs
  (normal UI requires distinct environments)

## Next

ENV-04 — Environment Drift Detection & History
