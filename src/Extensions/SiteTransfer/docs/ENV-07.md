# ENV-07 — Deterministic Promotion Planning

ENV-07 generates and validates deterministic promotion plans. It cannot approve or execute those plans and cannot modify a target environment.

## Pipeline

```text
ENV-02 Snapshots
        ↓
ENV-03 Comparison
        ↓
ENV-05 Dependency Graph
        ↓
ENV-06 Impact / Risk / Readiness
        ↓
ENV-07 Promotion Plan
```

Planning consumes persisted comparison, dependency analysis, and impact analysis. It does not recreate comparison, dependency extraction, or authoritative impact risk scoring. It never calls remote mutation endpoints.

## Immutable plan

A `PromotionPlan` is a first-class, immutable, auditable artifact. It references exact inputs:

| Input | Purpose |
| --- | --- |
| Source / target environments | Identity boundary |
| Source / target snapshots | Exact intended vs inspected state |
| Comparison | Difference set |
| Dependency analysis | Ordering + closure |
| Impact analysis | Risk, warnings, planning readiness |

Operational status may be marked `Stale` or `Superseded` without rewriting step payload.

## Schema & policy versions

| Constant | Value | Purpose |
| --- | --- | --- |
| `PromotionPlanSchemaVersion` | `1` | Plan result shape |
| `PromotionPlanPolicyVersion` | `1` | Ordering / closure / selection rules |

Independent from package, protocol, snapshot, comparison, dependency-graph, and impact schema versions.

## Statuses

| Status | Meaning |
| --- | --- |
| Draft | Reserved / non-executable draft |
| Ready | Executable-ready plan (approval is ENV-08) |
| Blocked | Unsafe or incomplete; no execution-ready steps |
| Stale | Source and/or target changed since planning |
| Superseded | Replaced by a newer plan for the same comparison |

Not introduced: Approved, Executing, Completed, RolledBack.

## Selection

- **Full comparison** — all eligible mutation differences
- **Selected changes** — user-selected subset

### Required dependency closure

Selecting a change that requires accompanying Added changes from the same comparison includes them with:

`SelectionReason = RequiredDependency`

versus user picks:

`SelectionReason = UserSelected`

Transitive closure is computed deterministically. Required dependencies are never silent.

### Delete selection safety

Deleting a dependency while an unselected dependent remains → `Blocked` (`UnsafeDelete`). Dependents are not auto-deleted.

## Step operations

| ENV-03 | Plan operation |
| --- | --- |
| Added | Create |
| Modified | Update |
| Removed | Delete |
| Unchanged | No step |
| Conflict / Unknown | Blocker (never mutation steps) |

No generic “Sync” steps. Destructive field-level changes may appear as `Update` with `Destructive = true`.

## Ordering

- Dependency relationships are authoritative
- Creates respect dependency-before-dependent
- Deletes reverse that (dependent before dependency)
- Updates wait for introduced accompanying Creates
- Deterministic tie-breaker for independent steps: **Create → Update → Delete**, then stable key
- Cycles that prevent safe ordering → `Blocked` with cycle evidence

## Projected target state

Pure simulation:

```text
Target Snapshot + Selected Plan Changes = Projected Target State
```

Used for dependency validation and descriptors. Does not mutate target. When a full post-mutation snapshot fingerprint cannot be constructed, a deterministic expected-state descriptor and per-step postconditions are persisted instead.

## Preconditions / postconditions

| Operation | Precondition (examples) | Postcondition (examples) |
| --- | --- | --- |
| Create | Target item absent; deps planned/present | Logical item exists = source semantic state |
| Update | Expected target fingerprint | Target semantic state = source |
| Delete | Expected target fingerprint; dependent safety | Logical item absent |

ENV-09 will enforce; ENV-07 defines and validates against known state.

## Warnings & blockers

- Warnings preserve ENV-06 advisory findings (risk not recalculated)
- Blockers include impact blocking, unresolved deps, conflicts, Unknown, cycles, stale inputs, identity mismatch, unsafe delete

## Fingerprints

- **PlanFingerprint** — schema/policy + input fingerprints + selection + steps + blockers/warnings (excludes plan id / timestamps / creator)
- **StepFingerprint** — per-step deterministic identity for approval/execution/audit

Identical inputs + selection + policy ⇒ identical closure, steps, order, blockers, warnings, fingerprints.

## Staleness & superseding

- Target fingerprint change → `Stale` / `TargetChanged`
- Source fingerprint change → `Stale` / `SourceChanged`
- Target registration identity change → `Blocked` / identity mismatch
- Plans are never silently regenerated; create a new plan
- Newer plans may mark older ones `Superseded`; history is retained

## Preflight

Read-only `Run Preflight`:

- Environment identity
- Source / target freshness
- Dependencies / blockers
- Step ordering metadata
- Preconditions against known state
- Destructive-step warnings
- Capability *requirements* (planning only — not remote capability claims)

Results: `Passed` | `PassedWithWarnings` | `Failed`

Preflight does not create, update, delete, sync, or promote.

## Persistence

Migration: `environment-manager-promotion-planning-v8`  
Table: `umbfyEnvironmentManagerPromotionPlans`

Stores plan, immutable input refs, steps payload, warnings, blockers, selection metadata, fingerprints, schema/policy versions, freshness/supersede status.

## Management API

| Method | Path | Notes |
| --- | --- | --- |
| POST | `/comparisons/{comparisonId}/plans` | Create (selection: all \| selected) |
| GET | `/plans` | List / filter |
| GET | `/plans/{id}` | Detail |
| GET | `/plans/{id}/steps` | Ordered steps |
| POST | `/plans/{id}/validate` | Freshness |
| POST | `/plans/{id}/preflight` | Preflight |

**No** `/execute` or `/approve` endpoints.

## Backoffice

From Compare / Impact:

- Create Promotion Plan (blocked when planning readiness is Blocked)
- Selection + automatic required-dependency inclusion (labeled)
- Plan detail, ordered steps, step detail
- Destructive / blocker / stale UX
- Run Preflight

No Deploy / Execute / Apply / Push / Sync / Promote Now controls.

## Capability discovery

Advertises: Identity, Health, CapabilityDiscovery, Snapshot, Compare, Drift, Dependencies, Impact, **Plan**.

Does **not** advertise: Approval, Promotion, Verification, Rollback.

## Security

- Sanitized snapshot/analysis metadata only
- No credentials, API keys, connection strings, or raw secret config in plans
- `remote mutation possible: NO`

## Limitations

- Expected target state may be a descriptor, not a full ENV-02 snapshot fingerprint
- Approval (ENV-08) and execution (ENV-09) are out of scope
- No override / force-plan controls for blockers

## Next

After merge: **ENV-08 — Promotion Approval & Governance**

ENV-08 must approve the exact immutable ENV-07 plan fingerprint. If the plan becomes stale or its fingerprint changes, approval must not carry forward automatically.
