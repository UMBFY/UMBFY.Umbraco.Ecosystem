# ENV-10 — Post-Promotion Verification & Destination State Proof

ENV-10 proves whether observed destination managed state matches the approved plan intent after an ENV-09 deployment.

**`Deployment.Succeeded` is not the same as verified.** Execution success records that controlled mutation steps reported success; it does not prove the final environment is correct.

**Verification captures an independent observation** — a fresh ENV-02 target snapshot — and compares it to expected state derived only from the persisted plan and deployment. Clients never submit expected state.

**Verification never repairs or rolls back.** It is read-only evidence. Repair/rollback is ENV-11.

## Security boundary

Deny by default for mutation. ENV-10 has no mutation, repair, or rollback endpoints.

Clients may submit only:

```text
Verify Deployment: <DeploymentId>
```

Expected state, step lists, and fingerprints come from server-side persisted ENV-07 / ENV-09 artifacts.

## Pipeline

```text
ENV-09 Deployment (terminal)
        ↓
ENV-10 Verify Request (DeploymentId only)
        ↓
Load deployment + immutable plan + planned baseline snapshot
        ↓
Capture fresh ENV-02 observed target snapshot
        ↓
Integrity / identity gates
        ↓
DeploymentVerificationEngine (pure)
        ↓
Persist immutable verification evidence
        ↓
Return status + summary + findings
```

## Critical invariants

1. **Succeeded ≠ verified** — A successful deployment can still verify as `Mismatch`, `Incomplete`, or `Failed`.
2. **Independent observation** — Observed snapshot id must differ from the deployment’s planned target baseline snapshot id when capture succeeds.
3. **No mutation** — Verification does not call schema mutation adapters, does not accept client expected state, and does not repair or roll back.

## Verification model

| Constant | Value |
| --- | --- |
| `VerificationSchemaVersion` | `1` |
| `VerificationPolicyVersion` | `1` |

### Statuses

`Pending` · `Running` · `Verified` · `VerifiedWithWarnings` · `Mismatch` · `Incomplete` · `Failed`

| Status | Meaning |
| --- | --- |
| `Verified` | All planned executed steps match; no unexpected managed changes; no dependency issues |
| `VerifiedWithWarnings` | Material state ok with warnings / unverifiable edges |
| `Mismatch` | Required destination state does not match plan intent |
| `Incomplete` | Partial / cancelled / not-executed steps prevent full proof |
| `Failed` | Gate failure (identity, integrity, missing baseline, capture failure) |

### Step statuses

`Matched` · `Mismatch` · `NotExecuted` · `NotFound` · `UnexpectedPresent` · `Unverifiable`

### Fingerprint

Deterministic from schema/policy versions, deployment fingerprint, plan fingerprint, expected-state descriptor, observed snapshot fingerprint, status, summary counts, ordered steps, unexpected changes, and findings. Excludes wall-clock timestamps that would break determinism.

## What is verified

| Check | Source of expected | Observed |
| --- | --- | --- |
| Create | Source/item fingerprint from plan | Present + fingerprint match |
| Update | Planned target fingerprint | Present + fingerprint match |
| Delete | Absence | Item absent (`Matched`); still present → mismatch |
| Unexpected changes | Planned baseline vs observed, minus planned keys | Added / Modified / Removed outside plan |
| Dependencies | Plan step dependency keys (ENV-05) | Present and resolved in observed graph |
| Target identity | Deployment target remote identity | Current registered identity |

Material mismatches and dependency issues never surface as `VerifiedWithWarnings`.

## Reverification

Verification is immutable. Correcting destination state requires an external change (or a new plan/deployment). Calling verify again creates a **new** verification record. Prior records remain listed for the deployment (`ListForDeployment`).

## Persistence

Migration: `environment-manager-verification-v11` (package plan step).

Tables store verification header, summary, step results, unexpected changes, and findings. Reload preserves fingerprint and summary.

## Management API

| Method | Path |
| --- | --- |
| POST | `/deployments/{deploymentId}/verify` |
| GET | `/deployments/{deploymentId}/verifications` |
| GET | `/verifications/{verificationId}` |
| GET | `/verifications/{verificationId}/steps` |
| GET | `/verifications/{verificationId}/findings` |

**Repair endpoint: NONE**  
**Rollback endpoint: NONE**

Actor (`StartedBy`) comes from authenticated back-office context. Permission gate: `UMBFY.EnvironmentManager.VerifyPromotion` (admins allowed in V1).

Live-validation disposable proof:

| Method | Path |
| --- | --- |
| POST | `/live-validation/proof/verification` |

## Capability discovery

Advertises: Identity, Health, CapabilityDiscovery, Snapshot, Compare, Drift, Dependencies, Impact, Plan, Approval, Promotion, **Verification**.

Does **not** advertise: Recovery (ENV-11). There is no separate Rollback capability.

## Client UX

Compare → Execute panel exposes **Verify Deployment** / **Verify Again** after a deployment exists. Phases communicate capture → planned checks → unexpected changes → dependencies. Results show status, summary counts, unexpected changes, findings, and history. Copy states that verification is read-only and that `Deployment.Succeeded` alone is not verified.

## Live proof coverage

`RunVerificationProofAsync` proves:

- Multi-step create/update verified (`Matched` counts, independent observed snapshot)
- Intentional external mismatch → `Mismatch`
- Unexpected modified item outside the plan
- Broken dependency after external delete
- Partial deployment → `Incomplete` / `NotExecuted`
- Delete → `Matched` (absent)
- Reverification after correction; both A and B retained
- Deterministic fingerprints under shuffled observed item order
- Persistence of verification A
- Target identity mismatch → `Failed`
- No remote mutation gateway / no repair path

Success detail: `LIVE VERIFICATION: PASS`.

## Limitations

- Verifies managed schema/config state covered by ENV-02 collectors only
- Does not verify content, media, filesystem, or package binaries
- Does not auto-repair or roll back
- Partial deployments remain `Incomplete` until replanned

## Next

ENV-11 — Recovery consumes verification and deployment evidence to restore supported managed state; ENV-10 itself never recovers or rolls back. See `docs/ENV-11.md`.
