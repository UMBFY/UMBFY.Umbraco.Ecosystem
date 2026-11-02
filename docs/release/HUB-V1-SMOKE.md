# HUB-V1 production-safe smoke

Routine smoke **must not** create charges, refunds, or mutate commercial state.

## Script

```bash
export ECOSYSTEM_API_BASE_URL="https://api.example"
export ECOSYSTEM_PORTAL_BASE_URL="https://portal.example"
export ECOSYSTEM_ADMIN_BASE_URL="https://admin.example"
./scripts/ecosystem-smoke-health.sh
```

## Checks

| Check | Expectation |
| --- | --- |
| API `/health/live` | 200 |
| API `/health/ready` | 200 when DB + critical config OK |
| Portal `/health/live` | 200 |
| Portal `/health/ready` | 200 when `ApiBaseUrl` set and API live reachable |
| Admin `/health/live` | 200 |
| Admin `/health/ready` | 200 when `ApiBaseUrl` set and API live reachable |

Optional manual follow-ups (still no payments):

1. Portal login page renders.
2. Admin login page renders.
3. Confirm version/build metadata labels on containers or deploy manifests.

## Failure interpretation

| Symptom | Likely cause |
| --- | --- |
| live fail | Process/container down |
| API ready fail | Database or fatal Production config |
| Portal/Admin ready fail | Missing `ApiBaseUrl` or API unreachable |
