# CUSTOMER-ACTIVATION-02 / 02.1 — Evidence Record

| Field | Value |
| --- | --- |
| **Date** | 2026-09-19 |
| **Branch (this evidence update)** | `cursor/customer-activation-02-1-staging-signoff-5f6f` |
| **develop SHA (post #114 merge)** | `225da053f288eca1afdd2b7c227fe0789cd24030` |
| **#113 on develop** | yes (`caf46b9` Merge pull request #113) |
| **#114 on develop** | yes (`225da05` Merge pull request #114) |
| **CA-02 / CA-02.1 Decision** | **BLOCKED** — real Azure staging / Stripe TEST / email / U17–U18 prerequisites missing from this agent environment |

## Prerequisites checked this run (CA-02.1)

| Prerequisite | Result |
| --- | --- |
| `git status` clean on `develop` after pull | PASS |
| develop contains CUSTOMER-ACTIVATION-01.1 (#113) | PASS |
| develop contains CA-02 SQL/refund hardening (#114) | PASS |
| Azure CLI (`az`) available + authenticated subscription | **FAIL** — `az` not installed; no `~/.azure` identity |
| Staging DNS `api-staging.umbfy.com` / portal / admin | **FAIL** — NXDOMAIN |
| Temporary Azure hostnames (`*.azurewebsites.net` guesses) | **FAIL** — NXDOMAIN |
| Stripe TEST secret + webhook secret in agent env | **FAIL** — not present (no `sk_test_` / webhook secret) |
| Real email provider credentials (non-Development) | **FAIL** — not present |
| SMTP sender wired for `Ecosystem:Email:Provider=Smtp` | **PASS (code)** — `SmtpEmailSender` added this branch; still needs real SMTP host credentials for delivery proof |
| Clean Umbraco 17 site + Hub/CG RC packages | **FAIL** — not available in this environment |
| Clean Umbraco 18 site + Hub/CG RC packages | **FAIL** — not available in this environment |
| GitHub Actions deploy / Azure secrets readable | **FAIL** — secrets API 403 for this integration |

**No Azure App Service / Azure SQL / Key Vault resources were created** — this agent cannot provision Azure without an authenticated subscription and cannot invent Stripe/email credentials.

## What prior agents already proved (still valid on develop)

### Local SQL Server “staging-like” stack (CA-02)

| Component | Result |
| --- | --- |
| SQL Server 2022 container + DB `umbfy_staging_ca02` | PASS |
| Ecosystem API (`SqlServer`, migrations on startup) | PASS — `/health/ready` healthy |
| Customer Portal (`:5175`) | PASS — login page 200 |
| Admin Portal (`:5195`) | PASS — login page 200 |
| Demo catalog (Content Guard → Pro) | PASS |

### SQL Server transaction + refund hardening (#114)

| Item | Result |
| --- | --- |
| `PortalAuthService.RegisterAsync` under `CreateExecutionStrategy` | PASS |
| `PaymentWebhookService.HandleAsync` under `CreateExecutionStrategy` | PASS |
| `RefundService`: provider call **outside** SQL retry; stable RefundId/idempotency | PASS |
| SQL Server recovery: provider success + DB reconcile failure → one refund row / one key | PASS |
| Validated refund-hardening commit | `f99bfcb21769756567cc8d9ad645dcf1e3cf2e14` |

### Still not Stripe TEST authority

Local checkout remained `Pending` until Test `complete-test`. That preserves webhook authority design but **does not** satisfy CA-02.1’s requirement for *real Stripe TEST webhook delivery* to a public HTTPS staging API.

## External blockers required for CA-02.1 PASS

Provide these to the agent (or complete out-of-band, then re-run this milestone):

1. **Azure staging**
   - Authenticated Azure subscription (service principal or interactive) usable from this environment
   - Permission to create: 1 Linux App Service Plan, 3 web apps (API/Portal/Admin), 1 Azure SQL DB, Key Vault (or app settings), optional App Insights (capped)
   - Preferred hostnames: `api-staging.umbfy.com`, `portal-staging.umbfy.com`, `admin-staging.umbfy.com` (or temporary `*.azurewebsites.net`)
2. **Stripe TEST**
   - `sk_test_…` secret key
   - Webhook signing secret for endpoint `https://<staging-api>/api/ecosystem/v1/payments/webhook`
   - TEST product/price mapped to Content Guard Pro via Admin (not hard-coded in UI)
3. **Real staging email**
   - Non-`Development` provider (`Smtp` or configured production provider) with deliverable mailbox/catcher for verification links
4. **Umbraco sites**
   - Clean U17 + clean U18 with Hub + Content Guard RC packages installable
   - Browser access for Connect → Activate flows
5. **Secrets injection** (never commit values)
   - `ConnectionStrings__Default`
   - `Ecosystem__Database__Provider=SqlServer`
   - `Ecosystem__Commerce__Provider=Stripe`
   - `Ecosystem__Commerce__StripeSecretKey`
   - `Ecosystem__Commerce__StripeWebhookSecret`
   - Portal/Admin JWT signing keys
   - License signing material
   - Email provider settings
   - Public API/Portal/Admin base URLs

## Explicit non-claims

- CUSTOMER-ACTIVATION-02 / **02.1 is not PASS**
- No hosted staging deploy performed this run
- No real Stripe TEST checkout/webhook
- No real U17/U18 browser sign-off
- No production LIVE Stripe work started

## Related

- HUB-12 gate: [HUB-V1-RELEASE-GATE.md](./HUB-V1-RELEASE-GATE.md)
- Production checklist: [HUB-V1-PRODUCTION-CHECKLIST.md](./HUB-V1-PRODUCTION-CHECKLIST.md)
- Offline license policy: [../ecosystem/LICENSE-OFFLINE-POLICY.md](../ecosystem/LICENSE-OFFLINE-POLICY.md)
