# Recovery

Assess and restore supported managed schema after a controlled deployment.

## Pipeline

```text
Assess (DeploymentId) → Recovery plan → Approve → Execute → Independent verify
```

## Support

Maps onto the same mutation matrix as promotion. Unsupported restore operations are blocked, never silently skipped as success.

## Non-goals

- Not a full database restore
- Values of a property that was removed do not come back with the property
- Not advertised as a separate `Rollback` capability — capability discovery uses **Recovery**

Requires **Professional+** (`Recovery.Execute`).
