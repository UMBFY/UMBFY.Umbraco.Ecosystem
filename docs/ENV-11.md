# ENV-11 — Rollback Recovery

ENV-11 restores **supported managed Umbraco state only** after a controlled ENV-09 deployment, using assessment → plan → approval → execute → independent verification.

**Recovery is not verified until independently inspected.** Execution status alone is not proof that the destination matches the intended restore; post-recovery verification captures a fresh observed snapshot and checks each recovery step.

ENV-11 does **not** advertise a separate `Rollback` capability. Capability discovery advertises **Recovery**.

## Security boundary

Deny by default. Clients may submit only:

```text
Assess Recovery: <DeploymentId>
Create Plan: <AssessmentId>
Request / Approve / Reject: <PlanId> / <ApprovalId> (+ acknowledgements)
Execute Recovery: <PlanId> (+ productionConfirmed when required)
```

Clients never supply recovery steps, fingerprints, or expected state. Actor identity comes from authenticated back-office context. Permission gate: `UMBFY.EnvironmentManager.RecoverPromotion` (admins allowed in V1).

## Pipeline

```text
ENV-09 Deployment (terminal: Succeeded / PartiallyApplied / Failed)
        ↓
ENV-11 Assess (DeploymentId) → Applied / Unapplied / Subsequent / Conflicts
        ↓
Create Recovery Plan (AssessmentId) — server-ordered restore steps
        ↓
Request Approval → Approve (destructive / critical ack as required)
        ↓
Execute Recovery (PlanId) — maps Restore* / RemoveCreated onto ENV-09 mutation adapters
        ↓
Independent post-recovery verification (fresh snapshot vs plan intent)
```

## Restore support matrix

Recovery operations map onto ENV-09 `MutationSupportMatrix` via `RecoveryRestoreSupport`:

| Recovery operation | Mapped plan operation |
| --- | --- |
| RestoreDeleted | Create |
| RestoreModified | Update |
| RemoveCreated | Delete |
| NoOp | NoOp |
| Blocked | (not restorable) |

Supported kinds for Create/Update/Delete (same as ENV-09 V1): DocumentType, ElementType, DataType, Template, DictionaryItem, Language.

**Unsupported** for standalone CUD (always blocked, never faked): Composition, Domain.

Unsupported kind/operation combinations produce `UnsupportedRestoreOperation` findings and Blocked steps — they are never silently skipped as success.

## Assessment readiness

| Status | Meaning |
| --- | --- |
| Eligible / EligibleWithWarnings | Plan may be created |
| Blocked | Conflicts, subsequent changes, new dependents, or unsafe deletes |
| Failed | Hard gate (e.g. identity mismatch, missing baseline) |
| Incomplete | Observation/integrity incomplete |

Blocked assessments must not mutate. Subsequent target changes and new dependents of created items block RemoveCreated.

## Persistence

Migration: `environment-manager-recovery-v12`

Tables: recovery assessments, recovery plans, recovery executions, recovery approvals.

## Management API

| Method | Path |
| --- | --- |
| POST | `/deployments/{deploymentId}/recovery/assess` |
| GET | `/deployments/{deploymentId}/recovery/assessments` |
| POST | `/recovery/assessments/{assessmentId}/plans` |
| GET | `/recovery/plans/{planId}` |
| POST | `/recovery/plans/{planId}/approval-requests` |
| POST | `/recovery/approvals/{approvalId}/approve` |
| POST | `/recovery/approvals/{approvalId}/reject` |
| POST | `/recovery/plans/{planId}/execute` |
| GET | `/recovery/executions` |
| GET | `/recovery/executions/{id}` |
| GET | `/recovery/executions/{id}/steps` |
| GET | `/recovery/executions/{id}/verifications` |

Live-validation disposable proof:

| Method | Path |
| --- | --- |
| POST | `/live-validation/proof/recovery` |

## Capability discovery

Advertises: Identity, Health, CapabilityDiscovery, Snapshot, Compare, Drift, Dependencies, Impact, Plan, Approval, Promotion, Verification, **Recovery**.

Does **not** advertise a separate Rollback capability — recovery is the rollback path.

## Client UX

Compare → after a deployment exists (especially PartiallyApplied / Failed / Succeeded with verification Mismatch or Incomplete), **Assess Recovery** opens assessment counts (applied / unapplied / subsequent / conflicts). Eligible assessments expose **Create Recovery Plan**, then **Request Approval**, destructive acknowledgement + **Approve**, then **Execute Recovery** (production confirm when required). Execution shows Restored / PartiallyRestored and independent verification outcome.

## Live proof coverage

`RunRecoveryProofAsync` proves (disposable fixtures):

- A. Update rollback (Article mandatory restore) → Restored / Verified
- B. Created picker+product RemoveCreated in dependency order → both gone
- C. Deleted template RestoreDeleted → present again
- D. Partial deployment: assess applied only, recover those
- E. Subsequent / third-state conflict → Blocked, zero mutation
- F. New dependent of created DataType → Blocked
- G. Wrong target identity → Failed (IdentityMismatch)
- H. Execute same recovery twice → same execution id / idempotent
- I. Forced later-step failure → PartiallyRestored (or documented skip)
- J. Tampered observed snapshot → independent verification Mismatch
- No unauthorized remote mutation gateway

Success detail: `LIVE RECOVERY: PASS`.

## Limitations

- Restores supported managed Umbraco schema/config state only (ENV-02 collectors / ENV-09 mutation matrix)
- Does not restore content, media, filesystem, package binaries, or arbitrary DB state
- Not verified until independently inspected after execution
- Composition/Domain standalone restore unsupported in V1
- Concurrent subsequent changes block recovery rather than force overwrite

## Next

ENV-12 — Backoffice UX hardening and operator workflows beyond the Compare recovery panel.
