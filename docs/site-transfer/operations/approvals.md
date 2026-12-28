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
