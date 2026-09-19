# CUSTOMER-ACTIVATION-02 — Evidence Record

| Field | Value |
| --- | --- |
| **Date** | 2026-09-19 |
| **Branch** | `cursor/customer-activation-02-e2e-signoff-5f6f` |
| **Evidence commit (pre-refund-hardening)** | `e931493fcbe328b80efefbb43a689dad53a1c561` — local SQL staging stack + registration/webhook strategy wrap |
| **Validated refund-hardening commit** | `f99bfcb21769756567cc8d9ad645dcf1e3cf2e14` — provider call outside SQL retry + SQL Server recovery tests + SQLite resume ORDER BY fix; local BillingApiTests + SqlServerPersistenceTests green |
| **Decision** | **BLOCKED** — external staging/Stripe/U17–U18 browser prerequisites missing |

## What this agent proved

### Local SQL Server “staging-like” stack

| Component | Result |
| --- | --- |
| SQL Server 2022 container + DB `umbfy_staging_ca02` | PASS |
| Ecosystem API (`SqlServer`, migrations on startup) | PASS — `/health/ready` healthy |
| Customer Portal (`:5175`) | PASS — login page 200 |
| Admin Portal (`:5195`) | PASS — login page 200 |
| Demo catalog (Content Guard → Pro) | PASS |

### Defect found and fixed during SQL Server E2E

**P1 (registration/webhook):** Portal registration failed on SQL Server with:

`SqlServerRetryingExecutionStrategy does not support user-initiated transactions`

Same class as CUSTOMER-ACTIVATION-01.1 assignment bug.

**Fix:** wrap user transactions in `CreateExecutionStrategy()` for:

- `PortalAuthService.RegisterAsync`
- `PaymentWebhookService.HandleAsync`

**Proof after fix:** register → Development email → verify → login → catalog → checkout (`Pending`) → Test `complete-test` → entitlement Active → Hub activation confirm → assignment + license issued — all against SQL Server.

### P1 refund financial correctness (PR #114 correction)

**Problem:** `RefundService.CreateRefundAsync` previously called `provider.CreateRefundAsync` **inside** `CreateExecutionStrategy().ExecuteAsync(...)`, with `refund.Id = Guid.NewGuid()` also inside that delegate. A transient SQL failure after a successful provider refund could retry with a new RefundId / new idempotency key and issue a second financial refund.

**Fix:**

1. Generate stable `RefundId` once **outside** the retryable DB delegate (or reuse an existing Pending row on recovery).
2. DB phase under execution strategy only: validate, insert `Pending` Refund, commit; return metadata (no tracked entities required for provider).
3. Provider phase **outside** the strategy: `IdempotencyKey = refundId.ToString("N")`.
4. Reconcile phase: update provider reference/status; apply succeeded totals exactly once; leave Pending on provider-success + DB failure so retry resumes the same row/key.

**SQL Server proof (Testcontainers):**

| Test | Result |
| --- | --- |
| `Portal_Registration_Transaction_Works_Under_SqlServer_Execution_Strategy` | PASS |
| `Payment_Webhook_Transaction_Works_Under_SqlServer_Execution_Strategy` | PASS |
| `Refund_Create_Succeeds_On_SqlServer_With_Provider_Outside_Strategy` | PASS |
| `Refund_Provider_Success_Then_Db_Reconcile_Failure_Recovers_Without_Duplicate_On_SqlServer` | PASS — 1 refund row, 1 logical provider refund key, `AmountRefundedMinor` applied once |

### Still not Stripe TEST authority

Checkout remained `Pending` until Test `complete-test` (browser redirect alone did **not** activate). That preserves webhook authority design, but **does not** satisfy CA-02’s requirement for *real Stripe TEST webhook delivery*.

### Concurrency regressions (SQL Server)

| Test | Result |
| --- | --- |
| Concurrent activation confirm | PASS |
| Concurrent final-slot assignment | PASS |
| Post-commit license issuance failure | PASS |

## External blockers (required for PASS)

1. **Deployed staging** API / Portal / Admin (Azure hostname OK if DNS not ready)
2. **Stripe TEST** secret + webhook secret + registered webhook to staging API
3. **Publicly reachable** staging API so Stripe can POST webhooks
4. **Real email** staging delivery (or approved staging mail catcher) for customer verification
5. **Clean Umbraco 17** site with Hub + Content Guard RC packages — browser Connect → Activate
6. **Clean Umbraco 18** site — same path
7. Lifecycle drills on Stripe TEST: payment failure / Grace / recovery / duplicate event

## Secrets / URLs (never commit values)

Required environment names (examples):

- `ConnectionStrings__Default`
- `Ecosystem__Database__Provider=SqlServer`
- `Ecosystem__Commerce__Provider=Stripe`
- `Ecosystem__Commerce__StripeSecretKey` (`sk_test_…`)
- `Ecosystem__Commerce__StripeWebhookSecret`
- `Ecosystem__Portal__JwtSigningKey`
- `Ecosystem__Admin__JwtSigningKey`
- license signing material
- email provider settings

## Related

- HUB-12 gate: [HUB-V1-RELEASE-GATE.md](./HUB-V1-RELEASE-GATE.md)
- Production checklist: [HUB-V1-PRODUCTION-CHECKLIST.md](./HUB-V1-PRODUCTION-CHECKLIST.md)
- Offline license policy: [../ecosystem/LICENSE-OFFLINE-POLICY.md](../ecosystem/LICENSE-OFFLINE-POLICY.md)
