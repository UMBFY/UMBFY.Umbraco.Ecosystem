# ENV-05 — Dependency Graph & Missing Dependency Detection

ENV-05 analyzes dependencies from sanitized snapshots and ENV-03 comparisons.

> ENV-05 analyzes dependencies but cannot modify or deploy them.

## Pipeline

```text
Umbraco
   ↓
ENV-02 Snapshot
   ↓
ENV-03 Comparison
   ↓
ENV-05 Dependency Graph
```

Dependency analysis never queries live Umbraco services.

## Graph direction

```text
Source depends on Target
Article → SEO Composition
```

`DependencyEdge.FromStableKey` depends on `DependencyEdge.ToStableKey`.

## Schema version

`DependencyGraphSchemaVersion = 1`

Independent from package, protocol, snapshot, and comparison schema versions.

Snapshot schema remains `1` — ENV-02 canonical data already contains compositions, `dataTypeKey`, templates, parents, and language references. No snapshot schema bump was required.

## Dependency types

| Type | Typical source |
| --- | --- |
| Composition | Document/Element type `compositions[]` |
| DataType | Property `dataTypeKey` |
| Template | `allowedTemplates[]`, `defaultTemplateAlias` |
| Parent | Dictionary parent, template master |
| Language | Language fallback, domain language |
| ConfigurationReference | Reserved / unsupported explicit cases |

## Required vs optional

- Property Data Types and compositions are **Required**
- Allowed/default templates and language fallbacks are **Optional** (definition can exist without them)

## Resolution states

| State | Meaning |
| --- | --- |
| Resolved | Identity established (strong or logical) |
| Missing | Referenced but absent |
| Ambiguous | Multiple candidates |
| Unsupported | Reference exists but cannot be evaluated safely |
| Invalid | Structurally invalid reference / invalid self-reference |

Strong identity is preferred. Logical identity (alias) is recorded with `MatchConfidence.Logical` and never silently upgraded to strong.

**Fuzzy matching is not used.**

## Extractors

- `DocumentTypeDependencyExtractor`
- `ElementTypeDependencyExtractor`
- `CompositionDependencyExtractor`
- `DataTypeDependencyExtractor` (V1: no arbitrary JSON GUID scanning)
- `TemplateDependencyExtractor`
- `DictionaryDependencyExtractor`
- `LanguageDependencyExtractor`
- `DomainDependencyExtractor`

## Evidence

Each edge carries an evidence path, e.g. `propertyGroups[content].properties[body].dataTypeKey`.

## Graph operations

- Forward dependencies (direct + transitive)
- Reverse dependents (indexed adjacency; O(degree))
- Cycle detection
- Self-reference handling
- Deterministic topological `DependencyOrder` (not a deployment plan)

## Comparison integration

ENV-03 remains authoritative for Added / Modified / Removed / Conflict / Unknown.

ENV-05 overlays missing-dependency detection for Source items against Target presence (strong then logical).

## Persistence / cache

Migration: `environment-manager-dependencies-v6`

Table: `umbfyEnvironmentManagerDependencyAnalyses`

Cache key: `SnapshotId + SnapshotFingerprint + DependencyGraphSchemaVersion (+ ComparisonId)`

Payload stores graph nodes/edges/missing/cycles — not full snapshot canonical data.

## Management API

- `GET …/snapshots/{snapshotId}/dependencies`
- `GET …/snapshots/{snapshotId}/dependencies/{identity}`
- `GET …/snapshots/{snapshotId}/dependents/{identity}`
- `GET …/comparisons/{comparisonId}/dependencies`
- `GET …/comparisons/{comparisonId}/missing-dependencies`

Filters: kind, dependency type, resolution, search, direct/transitive, skip/take.

## Backoffice

Compare detail shows dependency summary, missing dependencies, ambiguous candidates, and cycles for the selected difference.

## Capabilities

Advertises: `Identity`, `Health`, `CapabilityDiscovery`, `Snapshot`, `Compare`, `Drift`, `Dependencies`.

Does **not** advertise Impact (ENV-06), Plan, Approval, Promotion, Verification, or Rollback.

## Security

- Sanitized snapshots only
- Secrets are not scanned for references
- `remote mutation possible: NO`

## Limitations

- Data Type configuration entity references are not inventively discovered from JSON
- Content/Media kinds are not collected in V1 snapshots
- Topological order is dependency order only — not a promotion plan (ENV-07)
- Impact / safe-delete decisions belong to ENV-06

## Next

After merge: **ENV-06 — Impact Analysis & Change Risk Engine**
