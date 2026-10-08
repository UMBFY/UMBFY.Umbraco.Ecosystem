# ENV-08 — Promotion Approval & Governance

ENV-08 governs approval of immutable promotion plans. It cannot execute a plan or modify a managed environment.

## Pipeline

```text
ENV-07 Promotion Plan
        ↓
ENV-08 Governance Evaluation
        ↓
Approval Request
        ↓
Authenticated Review
        ↓
Approve / Reject
        ↓
Execution Eligibility (ENV-09 gate)
```

ENV-08 consumes immutable ENV-07 plans. It does not rebuild snapshots, comparisons, dependencies, impact, or plans. It does not recalculate ENV-06 risk.

## Critical invariant

Approval belongs to the exact immutable `PlanFingerprint`.

```text
Approval → PlanId → PlanFingerprint
```

If fingerprint A was approved, fingerprint B is not approved. Approval never transfers automatically.

## Approval model

| Constant | Value |
| --- | --- |
| `ApprovalSchemaVersion` | `1` |
| `ApprovalPolicyVersion` | `1` |

### Statuses

`Pending` · `Approved` · `Rejected` · `Invalidated` · `Cancelled`

### Decision kinds

`Approve` · `Reject`

Decisions are immutable. Mistakes require invalidation/cancellation and a new request — never edit a recorded decision.

### Request fingerprint

Deterministic from schema version, policy version, PlanId, PlanFingerprint, and requirement configuration. Excludes request timestamp and request ID.

## Binding

Each approval request persists:

- PlanId / PlanFingerprint
- Source & target snapshot fingerprints
- Impact fingerprint
- Plan schema & planning policy versions
- Approval schema & approval policy versions

## Policy (`ApprovalPolicy` / `IApprovalPolicyEvaluator`)

V1 defaults:

| Rule | Value |
| --- | --- |
| Standard / high-risk / destructive minimum approvals | `1` |
| `RequesterCanApproveOwnPlan` | `false` |
| Rejection reason required | `true` |
| Any rejection rejects the request | `true` |
| Destructive acknowledgement | required when plan has destructive steps |
| Critical acknowledgement | required when plan has Critical risk |
| Expiry | optional `ExpiresUtc` / configurable validity |

Architecture supports environment-specific and multi-approver policies later; V1 does not hard-code a global boolean incapable of that extension.

### Separation of duties

Where authenticated actor identity is available, the requester (and plan creator) cannot approve their own request when `RequesterCanApproveOwnPlan = false`. Result: `SelfApprovalNotAllowed`.

## Governance (`IGovernanceEvaluator`)

Answers: `CanRequestApproval`, `CanApprove`, `CanReject`, `ApprovalSatisfied`, `ExecutionEligible`, with reasons.

Controllers and UI must not embed the policy engine.

### Request preconditions

Plan exists, immutable, not superseded/stale, preflight Passed or PassedWithWarnings, valid identities, no blocking findings, planning readiness not Blocked, valid plan fingerprint.

### Decision-time revalidation

Before recording approval: plan exists, fingerprint matches, not stale/superseded, preflight acceptable, identity valid, actor authorized, acknowledgements satisfied. Never approve from stale UI data alone.

## Execution eligibility

| Status | Meaning |
| --- | --- |
| Eligible | Governance currently satisfied (does **not** execute) |
| NotApproved / Pending / Rejected / Invalidated / Cancelled | Not eligible |
| Stale / Blocked / PreflightFailed / IdentityMismatch / ApprovalExpired | Not eligible |

Freshness beats expiry: a stale plan invalidates approval even if `ExpiresUtc` is still in the future.

## Invalidation

Active Pending/Approved requests are invalidated (history retained) when:

- Plan becomes stale
- Plan is superseded
- Plan fingerprint changes
- Source/target logical identity mismatches
- Approval expires

## Audit events (append-only)

`ApprovalRequested` · `ApprovalGranted` · `ApprovalRejected` · `ApprovalCancelled` · `ApprovalInvalidated` · `ApprovalExpired` · `DestructiveRiskAcknowledged` · `CriticalRiskAcknowledged`

Never rewrite historical `Approved` into `Invalidated` without retaining both events.

## Persistence

Migration: `environment-manager-approval-governance-v9`  
Table: `umbfyEnvironmentManagerApprovalRequests`

Stores request, requirement, decisions payload, events payload, fingerprints, policy/schema versions, concurrency token. Decision + status + audit are transactional (`TryUpdateAsync` with optimistic concurrency).

## Management API

| Method | Path |
| --- | --- |
| POST | `/plans/{planId}/approval-requests` |
| GET | `/plans/{planId}/approval` |
| GET | `/approval-requests/{id}` |
| GET | `/approval-requests/{id}/history` |
| POST | `/approval-requests/{id}/approve` |
| POST | `/approval-requests/{id}/reject` |
| POST | `/approval-requests/{id}/cancel` |
| GET | `/plans/{planId}/execution-eligibility` |

**Execute endpoint: NONE**

Actor identity (`RequestedBy` / `ApprovedBy` / etc.) comes from authenticated back-office context only — never client-supplied `approvedBy`.

## Backoffice

Plan detail shows approval state, risk summary, fingerprint, request/approve/reject UX with required destructive/critical acknowledgements, invalidated messaging, history timeline, and execution eligibility. No Deploy button.

## Capability discovery

Advertises: Identity, Health, CapabilityDiscovery, Snapshot, Compare, Drift, Dependencies, Impact, Plan, **Approval**.

Does **not** advertise: Promotion, Verification, Rollback.

## Security

- Authenticated actor required for mutations
- Client-supplied approver trusted: **NO**
- Secrets / tokens never persisted as approval evidence
- `remote mutation possible: NO`
- Package mutates only its own governance/audit records

## Limitations

- V1 single-approver satisfaction (architecture ready for N)
- Environment-type-specific required counts not fully specialized yet
- Expiry is optional/configurable; freshness always wins
- Self-approval enforcement requires reliable authenticated actor identity

## Non-goals

No promotion execution, target mutation, mutation adapters, retry/partial execution, verification, rollback, force deploy, or approval bypass.

## Next

After merge: **ENV-09 — Controlled Promotion Execution**

ENV-09 must consume the exact approved ENV-07 plan and ENV-08 execution eligibility, and must revalidate identity, plan fingerprint, approval validity, freshness, preflight, and step preconditions before any mutation.
