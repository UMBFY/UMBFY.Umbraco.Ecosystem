# Approvals

Governance gate between plan and execution.

## Flow

```text
Request approval → Approve / Reject / Cancel → Execution eligibility
```

## Rules

- Fingerprint must remain bound to the plan
- Stale / superseded / rejected plans are not eligible
- Production may require explicit destructive/critical acknowledgements
- Advanced approval features require Professional+ entitlements

## Eligibility

Execution is allowed only when eligibility is `Eligible`. All other states deny mutation.

## Who may approve

By default the person who requested a promotion may not approve it. On a team that is the point of
the gate. On a one-operator site it is a dead end: nobody else exists, so the request stays Pending
for ever and `Approve` fails with `SelfApprovalNotAllowed`. The approval panel now says so, instead
of only failing on the click.

Configure it per site:

```json
{
  "UMBFY": {
    "EnvironmentManager": {
      "Approval": {
        "RequesterCanApproveOwnPlan": true,
        "StandardRequiredApprovals": 1,
        "HighRiskRequiredApprovals": 1,
        "DestructiveRequiredApprovals": 1
      }
    }
  }
}
```

- `RequesterCanApproveOwnPlan` — off by default. Turning it on trades the second pair of eyes for
  being able to ship alone. The audit trail still records that the same person requested and
  approved, so the decision stays visible after the fact.
- The three counts are floored at `1`: a count of `0` in configuration cannot remove the gate.

Set `RequesterCanApproveOwnPlan` to `true` in local and development configuration and leave it off
in Production unless a single person really is the release process.
