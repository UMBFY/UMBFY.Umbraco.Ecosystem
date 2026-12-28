# ENV-09 — Controlled Promotion Execution

ENV-09 is the first Environment Manager phase permitted to mutate target Umbraco schema state.

## Security boundary

**Deny by default.** Mutation occurs only when every required gate passes.

ENV-09 executes only persisted, approved, eligible ENV-07 plans. Clients cannot submit arbitrary mutation operations.

There is no generic arbitrary mutation API and no API that accepts client-generated mutation steps.

## Pipeline

```text
ENV-07 Immutable Plan
        ↓
ENV-08 Approval / Execution Eligibility
        ↓
ENV-09 Execution Request (PlanId only)
        ↓
Mandatory Revalidation
        ↓
Execution Lock
        ↓
Step Preconditions
        ↓
Controlled Mutation
        ↓
Step Result (read-after-write)
        ↓
Next Step (fail-fast)
        ↓
Deployment Result
        ↓
Execution Audit
```

## Exact-plan execution

The client may submit only:

```text
Execute Plan: <PlanId>
```

plus optional production acknowledgement. The server loads the persisted immutable plan. Plan fingerprint must match across persisted plan, approval, and eligibility.

Mismatch → `DENY EXECUTION` / `PlanFingerprintMismatch`. Never recalculate a different plan and continue.

## Execution eligibility

Consumes ENV-08 `ExecutionEligibility`. Allowed only when `Eligible`. Rejects NotApproved, Rejected, Invalidated, Stale, Blocked, PreflightFailed, IdentityMismatch, ApprovalExpired, and equivalents.

## Final revalidation (TOCTOU)

Immediately before the first mutation, revalidate plan existence, fingerprint, staleness/supersession, approval binding, policy, identities, target health, snapshot freshness, preflight, blockers, mutation capabilities, and deployment lock. Failure of any check → **no mutation**.

Do not rely solely on an earlier ENV-07 preflight; the target can change between approval and execution.

## Deployment model

| Constant | Value |
| --- | --- |
| `DeploymentSchemaVersion` | `1` |
| `ExecutionPolicyVersion` | `1` |

### Statuses

`Pending` · `Validating` · `Running` · `Succeeded` · `Failed` · `Cancelled` · `PartiallyApplied` · `RecoveryRequired`

`Succeeded` only when all intended steps succeeded. Partial mutations use `PartiallyApplied`. Ambiguous crash after mutation uses `RecoveryRequired` (no blind retry).

### Step statuses

`Pending` · `Validating` · `Running` · `Succeeded` · `Failed` · `Skipped` · `Cancelled`

### Fingerprint

Deterministic from schema version, execution policy version, PlanId, PlanFingerprint, target identity, and ordered plan-step fingerprints. Excludes runtime timestamps/statuses.

### Policy (V1)

- Fail-fast
- Sequential step execution (ENV-07 order authoritative)
- Durable target lock (one active schema deployment per target)
- Cancellation between steps (does not rollback)
- No automatic resume of partially applied deployments

## Locking

Scope: target environment → maximum one active schema deployment.

Durable ownership identifies deployment, target, acquisition time, lease expiry. Released after terminal state. Stale lease → `RecoveryRequired` diagnostic; do not assume abandoned deployment is safe to continue.

Concurrent same-target execution → `TargetDeploymentLocked`. Different targets may proceed independently.

## Preconditions

Before every mutation, ENV-07 preconditions must still hold:

| Operation | Gate |
| --- | --- |
| Create | Target item expected absent (`CreatePreconditionFailed` if present) |
| Update | Current fingerprint equals expected baseline |
| Delete | Fingerprint match + dependency safety |

Never silently convert Create → Update. Never overwrite unexpected state.

## Mutation adapters

`ISchemaMutationAdapter` exposes strongly typed Create / Update / Delete / Inspect only. No `ExecuteJson`, scripts, or direct Umbraco DB table writes.

Local implementation: `LocalUmbracoSchemaMutationAdapter` (supported Umbraco services).

Generic `IRemoteMutationGateway` remains **denied**. Narrow remote protocol:

```text
POST …/mutation/step
```

with authenticated caller, exact operation contract, expected identity/fingerprint, deployment/step correlation, and replay protection via `RemoteExecutionReceipt`.

## Supported mutation matrix (V1)

| Kind | Create | Update | Delete | Notes |
| --- | --- | --- | --- | --- |
| Document Type | Yes | Yes | Yes | Live-proven |
| Element Type | Yes | Yes | Yes | Adapter-supported |
| Data Type | Yes | Yes | Yes | Live-proven |
| Template | Yes | Yes | Yes | Live-proven (delete) |
| Dictionary Item | Yes | Yes | Yes | Adapter-supported |
| Language | Yes | Yes | Yes | Adapter-supported |
| Domain | No | No | No | Requires site/root binding |
| Composition relationship | No | No | No | Applied via owner type update |

Unsupported operations are **Blocked**, never faked.

## Dependency resolution

Dependencies resolve against existing target state or successful earlier plan steps. Before a dependent step, verify the dependency exists after prior success.

## Read-after-write

ENV-09 performs immediate read-after-write confirmation but does not replace ENV-10 post-deployment verification.

## Idempotency & replay

Deployment-level idempotency: repeated execute for the same successful plan fingerprint/target returns the existing deployment. Remote steps key on `DeploymentId + StepFingerprint`; duplicate completed requests return the prior receipt. Do not blindly retry after lost responses.

After partial application: recompare/replan required — do not auto-rerun from step 1.

## Failure & cancellation

Structured failure codes include PlanInvalid, ApprovalInvalid, PlanStale, IdentityMismatch, PreflightFailed, TargetLocked, CapabilityUnsupported, StepPreconditionFailed, DependencyMissing, MutationFailed, ReadBackFailed, Cancelled, RecoveryRequired, UnexpectedFailure.

Cancellation stops future work; it does not reverse already applied changes. Rollback is implemented in ENV-11.

ENV-09 does not provide rollback.

## Persistence

Migration: `environment-manager-controlled-promotion-v10`

Tables: deployments, deployment locks, remote execution receipts.

Intent is persisted before mutation (`Pending` → `Running` → result).

## Management API

| Method | Path |
| --- | --- |
| POST | `/plans/{planId}/execute` |
| GET | `/deployments` |
| GET | `/deployments/{id}` |
| GET | `/deployments/{id}/steps` |
| GET | `/deployments/{id}/events` |
| POST | `/deployments/{id}/cancel` |

**Rollback endpoint: NONE**

Actor (`StartedBy`) comes from authenticated back-office context. Permission gate: `UMBFY.EnvironmentManager.ExecutePromotion` (admins allowed in V1). Separation of duties remains architecturally distinct from compare/plan/approve.

Production targets require explicit `productionConfirmed` acknowledgement in addition to all other gates.

## Capability discovery

Advertises: Identity, Health, CapabilityDiscovery, Snapshot, Compare, Drift, Dependencies, Impact, Plan, Approval, **Promotion**.

Does **not** advertise: Verification, Recovery.

ENV-10 adds **Verification**; ENV-11 adds **Recovery** (there is no separate Rollback capability). See `docs/ENV-10.md` and `docs/ENV-11.md`.

## Limitations

- Schema/config promotion only — no content, media, filesystem, NuGet, or arbitrary DB migrations
- Sequential execution only
- No automatic rollback or full post-deployment verification
- Composition/Domain standalone CUD not supported in V1
- Partial failure requires recompare/replan

## Next

ENV-10 — Post-Promotion Verification & Destination State Proof consumes the exact ENV-09 deployment record and must not treat `Deployment.Succeeded` alone as proof that the final environment is correct.
