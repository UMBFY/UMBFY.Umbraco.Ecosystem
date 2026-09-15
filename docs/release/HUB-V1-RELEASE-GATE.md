# HUB-V1 — Release Gate Report

| Field | Value |
| --- | --- |
| **Version** | Hub / Ecosystem V1 (HUB-12) |
| **Date** | 2026-09-15 |
| **Branch** | `cursor/hub-12-commercial-e2e-release-gate-5f6f` |
| **Commit** | `fcbe359b58d1ae4ce2ba9a2654b36bbacf1042b8` |
| **Environment validated** | Automated Test host (Test payment provider, Development email, SQLite) |
| **Launch decision** | **READY_WITH_EXTERNAL_SETUP** |

## Summary

HUB-12 proves integrated commercial readiness of the UMBFY Ecosystem software stack. HUB-01..HUB-11 capabilities are exercised together via golden-path API evidence, focused regression suites, publishable artifacts, ops docs, and operator runbooks.

Production **hosting** (DNS, Stripe Live credentials, email domain, managed DB backups, alert destinations) remains an external setup checklist — not a software P0/P1 defect.

## Capability matrix

See [HUB-V1-CAPABILITY-MATRIX.md](./HUB-V1-CAPABILITY-MATRIX.md).

| Area | Status |
| --- | --- |
| Identity | PASS |
| Organizations | PASS |
| Catalog | PASS |
| Checkout | PASS |
| Payments (sandbox/Test) | PASS |
| Subscriptions | PASS |
| Billing | PASS |
| Dunning | PASS |
| Refunds | PASS |
| Entitlements | PASS |
| Installations | PASS |
| Licensing | PASS |
| Hub | PASS |
| Releases/Updates | PASS |
| Support | PASS |
| Notifications | PASS |
| Admin | PASS |
| Observability | PASS |
| Backup/Restore (SQLite isolated verify) | PASS |
| Security | PASS |
| Deployment artifacts | PASS |

## E2E results

### Golden path (`Hub12GoldenPathApiTests`)

| Scenario | Result |
| --- | --- |
| Register → verify → catalog → checkout → entitlement → installation → license → Admin onboarding complete | PASS |
| Trial → Trialing + Active trial entitlement + TrialStarted notification | PASS |
| Payment failure → PastDue/Grace/dunning → recovery → Active/Recovered | PASS |
| Support internal note silent; public reply publishes | PASS |
| Cross-org subscription read blocked | PASS |

### Supporting integrated suites (evidence)

- Commerce / billing / refunds / cancel: `CommerceApiTests`, `BillingApiTests`
- Notifications / onboarding / outbox delivery: `NotificationApiTests`
- Admin catalog + roles: `AdminCatalogApiTests`, `AdminApiTests`
- Security cookies/headers: `PortalSecurityTests`
- Health / ops / backup verify: `ProductionHealthApiTests`, `ProductionOpsTests`
- Hub exactly-once multi-package: `HubRegistrationExactlyOnceTests`
- Package update evaluation: release API + update evaluator tests

### Regression executed for this gate

| Suite | Result |
| --- | --- |
| `UMBFY.Ecosystem.Api.Tests` (full) | PASS (56) |
| Focused commerce/billing/notification/admin/ops/security filter | PASS (49) |
| `UMBFY.Umbraco.Hub.Tests` (registration/controller filter) | PASS (11) |
| `UMBFY.Ecosystem.Portal.Tests` | PASS (10) |
| `UMBFY.Ecosystem.Domain.Tests` | PASS (65) |
| `UMBFY.Ecosystem.Infrastructure.Tests` | PASS (27) |
| `UMBFY.Umbraco.Hub.Ecosystem.Tests` | PASS (5) |
| API / Portal / Admin `dotnet publish -c Release` | PASS |
| Docker image build in this agent environment | NOT RUN (docker CLI unavailable); Dockerfiles present |

## Security results

| Control | Evidence |
| --- | --- |
| Tenant isolation | Golden path + commerce/billing/portal IDOR tests |
| Customer vs Admin auth separation | Portal JWT denied on admin routes |
| Webhook signature + idempotency | Commerce/billing webhook tests |
| Production demo-key rejection | `ProductionStartupValidator` + `ProductionOpsTests` |
| Cookie / CSRF / headers | `PortalSecurityTests` |
| Log redaction | `ProductionOpsTests` |
| Internal support notes never notify | Golden path + `NotificationApiTests` |

No production secrets are stored in this document.

## Backup / restore proof

| Step | Evidence |
| --- | --- |
| SQLite backup create | `SqliteDatabaseBackupService` + `ProductionOpsTests` |
| Isolated verify / integrity counts | Backup verify path + [BACKUP-RESTORE.md](../ecosystem/BACKUP-RESTORE.md) |
| Managed SQL Server/Postgres backups | Documented as provider-native (external) |

## Outbox SQLite fix (HUB-12)

`CommercialOutboxProcessor` DateTimeOffset availability filtering and abandoned-lease recovery are client-evaluated for EF Core SQLite translation limits (same pattern as HUB-09/HUB-11 billing/notification filters). Without this, notification outbox delivery failed under the Test host.

## Known limitations (V1)

- Commerce E2E uses the **Test** payment provider abstraction in CI; Stripe Live cutover is external.
- SQLite DateTimeOffset filters are client-evaluated in several paths for EF Core SQLite compatibility.
- Admin Razor UI has no dedicated automated UI suite (API coverage is the authority).
- Operations operator role policy exists; dedicated role Fact coverage is thinner than SuperAdmin/Finance/Support.
- Docker builds not executed in this cloud agent (CLI absent); Dockerfiles and `dotnet publish` artifacts validated.

## P2 / P3 issues

| ID | Severity | Notes |
| --- | --- | --- |
| P2-1 | P2 | Production Stripe sandbox rehearsal against Live-adjacent Test keys not run in this environment |
| P2-2 | P2 | Full multi-package Umbraco site manual install rehearsal not captured as video in this run (Hub unit exactly-once PASS) |
| P2-3 | P2 | Off-host backup sync / managed DB PITR must be configured by hosting |
| P3-1 | P3 | Expand Operations-role API authorization Facts |
| P3-2 | P3 | Admin UI automated smoke beyond health probes |

**P0 = 0. P1 = 0.**

## External production dependencies

- Public DNS + TLS for API, Customer Portal, Admin Portal
- Production database (non-demo) + migration job policy
- Stripe **Live** keys + webhook endpoint registration
- Production email provider + domain authentication
- Non-demo JWT / license signing secrets in a secret store
- Backup destination + alert destination
- Reverse proxy trusted addresses / CORS allow-list as required

Checklist: [HUB-V1-PRODUCTION-CHECKLIST.md](./HUB-V1-PRODUCTION-CHECKLIST.md)  
Smoke: [HUB-V1-SMOKE.md](./HUB-V1-SMOKE.md) · `scripts/ecosystem-smoke-health.sh`  
Runbooks: [docs/runbooks/README.md](../runbooks/README.md)

## Post-V1 backlog (explicitly deferred)

- Automatic NuGet/package upgrades
- Rollback automation
- Marketplace discovery
- Reseller portal
- Enterprise SSO
- CRM / marketing automation
- Usage-based billing
- Advanced analytics
- AI diagnostics
- Multi-provider payment routing
- Accounting integrations
- SMS/WhatsApp / live chat

## Launch decision

```text
READY_WITH_EXTERNAL_SETUP
```

**Application software is launch-ready for Hub V1.** Production environment provisioning and Live provider cutover remain external.
