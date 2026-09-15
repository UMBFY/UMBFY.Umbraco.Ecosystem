# HUB-V1 capability matrix

Classification rules:

| Status | Meaning |
| --- | --- |
| **PASS** | Capability works with integrated evidence (API/E2E/ops tests or verified runbooks + artifacts), not unit tests alone |
| **PARTIAL** | Core path works; edge coverage or live-provider proof incomplete |
| **BLOCKED** | P0/P1 software defect remains |
| **NOT REQUIRED FOR V1** | Explicitly deferred |

Evidence references use repository test/doc paths. External Production hosting is tracked separately in the release gate.

| Capability | Status | Evidence |
| --- | --- | --- |
| Identity | PASS | Portal register/verify/login/lockout (`PortalApiTests`, `Hub12GoldenPathApiTests`) |
| Organizations | PASS | Membership + default org on register; Admin org detail |
| Catalog | PASS | Portal catalog + Admin create/publish (`CommerceApiTests`, `AdminCatalogApiTests`) |
| Checkout | PASS | Portal checkout + Test complete (`CommerceApiTests`, `Hub12GoldenPathApiTests`) |
| Payments | PASS (sandbox/Test) | Verified webhook authority; Stripe Live = external setup |
| Subscriptions | PASS | Active/Trialing/PastDue/cancel (`CommerceApiTests`, `BillingApiTests`) |
| Purchases | PASS | One-time purchase path in commerce domain (where catalog billing type supports it) |
| Billing | PASS | Invoices, payments, reconciliation (`BillingApiTests`) |
| Dunning | PASS | Failure → PastDue/Grace → Recovered (`BillingApiTests`, `Hub12GoldenPathApiTests`) |
| Refunds | PASS | Partial/full/over-refund denied (`BillingApiTests`) |
| Entitlements | PASS | Issuance on paid/trial; grace policy (`CommerceApiTests`, billing flows) |
| Installations | PASS | Register/heartbeat/org attach (`EcosystemApiTests`, golden path) |
| Licensing | PASS | Assign → Active license; revoke; Hub offline policy (`CommerceApiTests`, Hub license tests) |
| Hub | PASS | Exactly-once multi-package registration (`HubRegistrationExactlyOnceTests`) |
| Updates | PASS | Evaluator states + Portal/Admin surfaces (`PackageUpdateEvaluatorTests`, release API tests) |
| Support | PASS | Hub/Portal submit; Admin queue; internal note silent (`NotificationApiTests`, Hub support tests) |
| Notifications | PASS | Dedupe, preferences, outbox delivery, categories (`NotificationApiTests`) |
| Admin | PASS | Unified org view, roles, catalog/finance/ops (`AdminApiTests`, catalog/billing) |
| Observability | PASS | Health live/ready, correlation, metrics, alerts (`ProductionHealthApiTests`, `ProductionOpsTests`) |
| Backups | PASS (SQLite evidence) | Create + isolated verify (`ProductionOpsTests`, `BACKUP-RESTORE.md`); managed SQL = external |
| Restore | PASS (isolated verify) | SQLite verify path + runbook; Production cutover = external drill |
| Security | PASS | Tenant isolation, CSRF/cookies, webhook sig, prod key guards, log redaction |
| Deployment | PASS (artifacts) | Independent Dockerfiles + smoke script; live Production host = external |

## Environment strategy

| Environment | Commerce | JWT/signing | Seeds | Public URLs |
| --- | --- | --- | --- | --- |
| Development | Provider `Test` | Demo Dev keys allowed | Demo seeds allowed | localhost |
| Test/Sandbox | Test provider or Stripe Test | Non-prod keys | Controlled fixtures | sandbox origins |
| Production | Stripe Live only (Test rejected) | Non-demo ≥32-char keys required | Demo seeds fatal | Public HTTPS; localhost rejected |

Mixing Test Stripe keys, demo JWT keys, or localhost origins in Production fails startup via `ProductionStartupValidator`.
