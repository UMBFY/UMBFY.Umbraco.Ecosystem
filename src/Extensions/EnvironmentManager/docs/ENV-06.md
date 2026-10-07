# ENV-06 — Impact Analysis & Change Risk Engine

ENV-06 analyzes the potential structural impact and risk of changes. It does not deploy, synchronize, approve, or modify either environment.

## Pipeline

```text
ENV-03 Comparison
        +
ENV-05 Dependency Graph
        ↓
ENV-06 Impact Engine
        ↓
Change Nature / Blast Radius / Risk / Planning Readiness
```

Impact analysis is executable entirely against persisted comparison and dependency analysis data. It does not query Umbraco, recreate dependency extraction, or call remote mutation endpoints.

## Impact vs risk

| Concept | Question |
| --- | --- |
| **Impact** | What can this change affect? (dependents, blast radius, missing deps) |
| **Risk** | How dangerous is applying this change? (score, level, blocking) |

These are modeled separately. Risk is not an opaque aggregate of impact alone.

## Schema & policy versions

| Constant | Value | Purpose |
| --- | --- | --- |
| `ImpactAnalysisSchemaVersion` | `1` | Impact result shape |
| `ImpactRiskPolicyVersion` | `1` | Scoring thresholds and factor weights |

Independent from package, protocol, snapshot, comparison, and dependency-graph schema versions. Historical analyses remain tied to the policy version under which they were produced.

## Change nature

| Nature | Typical origin |
| --- | --- |
| Additive | DifferenceState.Added |
| Modification | DifferenceState.Modified without destructive field evidence |
| Destructive | DifferenceState.Removed, or Modified with structural field removals |
| Conflict | DifferenceState.Conflict |
| Unknown | DifferenceState.Unknown / unsupported |

Not every Modified item is Destructive. Field-level evidence decides.

## Destructive detection

Deterministic rules include:

- Item removed (`DifferenceState.Removed`)
- Property removed (target-only structural property path under Source→Target promotion)
- Composition removed
- Template reference removed
- Other structural field removals on known schema paths
- Mandatory property becoming required (`false → true` on Source)

ENV-03 `FieldChangeType.Added` means the field exists only on Target; applying Source would remove it — treated as destructive for impact.

## Blast radius

Built from ENV-05 reverse dependency traversal (reusable indexes; not per-rule graph walks):

- **Direct** dependents
- **Transitive** dependents (bounded by policy depth / return caps)
- Cycles and truncation are recorded; never silently omit risk evidence

Unchanged items may appear as affected dependents; they do not create their own findings.

## Missing dependencies & accompanying changes

ENV-05 may report a required dependency missing on the current Target. ENV-06 distinguishes:

| Case | Result |
| --- | --- |
| Missing on current target **and** supplied as Added in the change set | Advisory (`MissingDependencySatisfiedByChangeSet`) — not blocking |
| Missing on current target **and not** in the change set | Blocking (`RequiredDependencyMissing`) |

Lightweight `ProjectedChangeSet` reasoning is analysis-only. Snapshots are never mutated.

## Risk factors & scoring

Each finding aggregates deterministic `RiskFactor` records (`Code`, `Weight`/`Contribution`, `Message`, `Evidence`, optional `BlocksAutomaticPlanning`).

Score range: **0–100**, clamped. Duplicate factors (same code + evidence + message) are collapsed. Rule registration order does not affect output; factors are sorted deterministically.

Default bands (policy v1):

| Score | Level |
| --- | --- |
| 0–19 | Info |
| 20–39 | Low |
| 40–59 | Medium |
| 60–79 | High |
| 80–100 | Critical |

Critical is reserved for strong evidence (unresolved required dependency, conflict, invalid dependency, large proven removal blast radius, etc.). Cosmetic / simple additive changes stay Low.

## Blocking vs advisory

| Disposition | Meaning |
| --- | --- |
| Advisory | Elevated or informational risk; planning may proceed with warnings |
| Blocking | Structurally prevents safe automatic planning (ENV-07 input) |

Blocking conditions include: Conflict, RequiredDependencyMissing, Invalid dependency, Ambiguous dependency, Cycle preventing safe ordering, Unknown/unsupported critical dependency semantics.

## Planning readiness

| State | Meaning |
| --- | --- |
| Ready | No blocking findings; no elevated non-blocking High/Critical advisory findings |
| ReadyWithWarnings | No blockers, but High/Critical advisory risks exist |
| Blocked | One or more blocking findings |

`ReadyForPlanning` is **not** approval, safe-to-deploy, or authorization. It only means enough deterministic information exists for ENV-07 to construct a plan.

No user override / force-deploy controls in ENV-06.

## Persistence

Migration: `environment-manager-impact-v7`

Table: `umbfyEnvironmentManagerImpactAnalyses`

Stores comparison/snapshot references, dependency graph fingerprint, schema + policy versions, summary, fingerprint, and findings JSON.

Reuse key: comparison fingerprint + dependency graph fingerprint + impact schema + policy version.

## Management API

- `POST …/comparisons/{comparisonId}/impact`
- `GET …/comparisons/{comparisonId}/impact`
- `GET …/impact/{impactId}`
- `GET …/impact/{impactId}/findings` (filters: risk, disposition, nature, state, kind, destructiveOnly, search, skip/take)

## Backoffice

Compare view shows overall risk summary, per-change risk indicators, finding detail (reasons, risk breakdown, missing dependency accompanying status, blast radius lists, destructive labels, planning readiness). Comparison and impact remain distinct concepts.

## Capabilities

Advertises: `Identity`, `Health`, `CapabilityDiscovery`, `Snapshot`, `Compare`, `Drift`, `Dependencies`, `Impact`.

Does **not** advertise Plan, Approval, Promotion, Verification, or Rollback.

## Security

- Operates only on sanitized persisted analysis data
- Does not expose API keys, connection strings, or credentials
- Risk evidence must not leak filtered canonical secret values
- `remote mutation possible: NO`

## Limitations

- Projected state is a lightweight change-set model, not a full simulated target snapshot
- Exact business/customer blast radius is not claimed — structural only
- Drift context may be surfaced but does not automatically inflate every score
- ENV-07 planning is out of scope

## Next

After merge: **ENV-07 — Deterministic Promotion Planning**

ENV-07 must consume ENV-03 comparison + ENV-05 dependencies + ENV-06 impact/readiness rather than rebuilding those decisions.
