# CUSTOMER-ACTIVATION-02 / 02.1 / 02.2 — Evidence Record

| Field | Value |
| --- | --- |
| **Date** | 2026-09-25 |
| **Branch (this evidence update)** | `cursor/customer-activation-02-2-staging-provision-5f6f` |
| **develop SHA** | `dc6a03b04408b1783b692dc46ac91416643f14cf` (Merge #115) |
| **#113 on develop** | yes |
| **#114 on develop** | yes |
| **#115 on develop** | yes (`SmtpEmailSender`) |
| **CA-02.2 Decision** | **BLOCKED** — no Azure authentication / deploy credentials; cannot provision staging |

## CA-02.2 prerequisite check (this run)

| Check | Result |
| --- | --- |
| `develop` HEAD = `dc6a03b04408b1783b692dc46ac91416643f14cf` | PASS |
| working tree clean | PASS |
| Existing `infra/` / `deploy/` / Bicep / Terraform | **absent** |
| Dockerfiles for API / Portal / Admin | present (`src/Ecosystem/*/Dockerfile`) — container images only; no Azure publish workflow |
| `.github/workflows` Azure deploy (`azure/login`, `webapps-deploy`, OIDC) | **absent** — CI builds/publishes locally in job only |
| GitHub Environments | **none** (`total_count: 0`) |
| GitHub Actions secrets readable by this agent | **FAIL** — API 403 |
| `az` CLI | **FAIL** — not installed |
| `~/.azure` session / managed identity | **FAIL** — none |
| Env vars `AZURE_*` / `ARM_*` / Stripe / SMTP | **FAIL** — none present |
| Staging DNS / `*.azurewebsites.net` | **FAIL** — NXDOMAIN |

### Exact missing credentials / access (stop condition)

Per milestone rule: *if neither Azure authentication nor usable GitHub deployment credentials exist → STOP*.

Required before CA-02.2 can continue:

1. **Azure**
   - Authenticated subscription (service principal or interactive `az login`)
   - Permission to create RG / App Service Plan / 3 Web Apps / Azure SQL / optional Key Vault + App Insights
2. **GitHub deploy path (alternative)**
   - `AZURE_CLIENT_ID` / `AZURE_TENANT_ID` / `AZURE_SUBSCRIPTION_ID` (OIDC) **or** `AZURE_CREDENTIALS`
   - A workflow that deploys Ecosystem hosts (does not exist today)
3. **Stripe TEST** — `sk_test_…` + webhook signing secret
4. **SMTP** — host/user/password for `Ecosystem:Email:Provider=Smtp`
5. **Umbraco** — clean U17 + U18 with Hub + Content Guard RC packages

**No Azure resources were created this run. No secrets invented.**

## Prior proofs still valid on develop

| Area | Status |
| --- | --- |
| Local SQL Server staging-like E2E | PASS (prior CA-02) |
| Registration / webhook `CreateExecutionStrategy` | PASS (#114) |
| Refund provider outside SQL retry + recovery | PASS (#114) |
| `SmtpEmailSender` when `Provider=Smtp` | PASS (code, #115) — needs real SMTP for delivery |
| Stripe TEST webhook authority on hosted staging | **not proven** |
| Real U17 / U18 browser Connect → Activate | **not proven** |

## Related

- [HUB-V1-RELEASE-GATE.md](./HUB-V1-RELEASE-GATE.md)
- [HUB-V1-PRODUCTION-CHECKLIST.md](./HUB-V1-PRODUCTION-CHECKLIST.md)
- [../ecosystem/LICENSE-OFFLINE-POLICY.md](../ecosystem/LICENSE-OFFLINE-POLICY.md)
