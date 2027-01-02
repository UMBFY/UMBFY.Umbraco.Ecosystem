# INQ-09E.4 — Commercial acceptance

Status: automated acceptance prepared; real Sandbox/operational acceptance not recorded. No live product or price, real payment, release or deployment authorization.

## Automated Test-provider gate

Run the focused fixture against the checked-out Inqivo integration branch:

```bash
dotnet test tests/UMBFY.Ecosystem.Api.Tests --filter FullyQualifiedName~InqivoCommercialAcceptanceApiTests
dotnet test tests/UMBFY.Ecosystem.Api.Tests -p:UmbracoChannel=17 --filter FullyQualifiedName~InqivoCommercialAcceptanceApiTests
```

The fixture uses a new disposable SQLite API per billing type, forces the Test provider with an ephemeral HMAC secret and Development email sink, and invokes the real commercial outbox/dunning services deterministically. It uses the real Admin catalogue/publish, customer sign-up, activation, checkout, payment/refund webhooks, and installation licence endpoints. The response is deserialized into the Shared installation licence DTO and evaluated by the same mapper called by Hub. No fixture reads or patches live data or directly creates paid entitlement rows.

| Journey | Expected evidence |
| --- | --- |
| Both plan types | Free on the same linked production-named installation before checkout payment; exact four Pro keys after payment; one paid entitlement, assignment and licence, not a second record on repeated completion. |
| Subscription | Paid invoice and single payment; Grace after provider failure; suspended paid source and original Free licence after simulated grace exhaustion; reactivation of the same paid entitlement, assignment and licence after the paid renewal event; renewed validity; cancel-at-period-end retains paid access then returns to the original Free licence after the expired-period/cancellation events, paid source and licence expired. |
| Perpetual | Paid purchase, no usage end date or subscription, full Test-provider refund, one refund only on replay, original paid entitlement/licence revoked, original Free licence effective after refund, late verified payment cannot revive the revoked grant. |

The existing Inqivo host suites test database-backed retention and restrictions with controlled entitlement snapshots, not with a live remote API. The commercial fixture uses the real API and Shared mapper but not an actual Umbraco installation or Hub cache. Review both suites, on both supported Umbraco channels, before claiming automated acceptance.

## Remaining real Sandbox and connected-host acceptance

For a fresh loopback-only Staging API, Admin and Portal on a private development machine, see [INQ-09E.5 local Sandbox setup](SANDBOX-SETUP.md). It isolates platform records and test configuration; it does not run the payment or connected-host acceptance automatically.

Use a disposable API, Admin, Portal, database and two separate disposable Umbraco 17/18 installations or repeat from clean isolated databases. Configure real **test-mode** credentials privately (local secrets or environment only) and never send them in chat or commit them. Follow the [shared Stripe Sandbox purchase acceptance](../../../../docs/ecosystem/STRIPE-SANDBOX-PURCHASE-ACCEPTANCE.md) for the one-time purchase and signed-event proof. No production payment keys, domains, data or real payment methods.

Create a single disposable Inqivo catalogue per isolated environment with a Free plan, a monthly Pro subscription and a one-time perpetual Pro plan; both active paid plans must explicitly select all four Pro capabilities. Publish the two prices in Sandbox only. Use separate customer organizations and test installations so only one paid source is effective at a time. Connect actual Hub credentials using the normal activation journey and verify the production-like canonical application URL is not a local development host. Do not configure localhost, *.local or *.test as the canonical URL for this gate; that would bypass paid restrictions.

On each host before paying, publish a form, accept a synthetic enquiry, and verify ordinary forms/records/CSV and independently permissioned erasure. Use a native administrator within the correct site-root scope. Capture a baseline with no real personal data.

| Phase | Sandbox action | Required host result |
| --- | --- | --- |
| Pending | Begin checkout but do not pay; confirm same installation is connected. | Free form records remain usable; no paid access or paid grant from the return URL. |
| Paid subscription | Complete an actual test-mode recurring checkout; observe verified event and assigned licence; refresh Hub. | Create a synthetic contact/lead and a paid workflow, inspect analytics and record identifiers privately. Pro features work, Free features unchanged. |
| Subscription loss | Exercise a real test-mode payment failure and grace exhaustion or effective cancellation (use the provider's supported test lifecycle and actual service processing; not invented webhooks). | After refresh, paid CRM/workflow/analytics no longer accessible, paid execution not claimed, stored rows and histories unchanged, Free email/records continue, authorized privacy-only lookup/erasure remains available. |
| Renewal / recovery | Complete a genuinely successful test-mode renewal/recovery for the same subscription and refresh. | Same retained lead and workflow identities visible again, permitted queued work resumes in order, no duplicate grant or delivery. |
| Scheduled cancellation | Cancel at period end, check entitlement remains usable within the paid term and then expires. | Before effective end Pro remains; after effective end/refresh paid features hidden with retained data and Free access. |
| One-time payment | Complete an actual test-mode one-time checkout; run the shared verifier through pending, paid and payment replay. | Same installation receives explicit Pro keys with no usage expiry; no recurring subscription. Record a separate synthetic lead/workflow. |
| Full refund | Use the existing Admin full refund flow once, wait for confirmed provider state, then run shared refunded and replay verification. | Paid grant revoked, host returns to Free after refresh; paid records retained, no duplicate refund, no resurrection from redelivered payment. |
| Cleanup | Revoke disposable tokens and credentials; destroy only the approved disposable environment according to the operations runbook. | No production data, payment or catalogue affected. |

If an actual Sandbox environment, provider keys, or a host are unavailable, record the gate as **Not run**, not as a passing result. The verifier is read-only; it does not make payments or refund them. Never infer real provider acceptance from synthetic Test-provider events, fixture tests, UI screenshots or a successful connection check.

### Acceptance record (fill with redacted evidence only)

- Commit and Umbraco channel / database provider:
- Automated CI and focused fixture results:
- Isolated Sandbox platform and real host confirmation:
- Subscription pending / paid / failure / recovery / cancellation: Not run
- Perpetual pending / paid / replay / refund / replay: Not run
- Actual Hub licence refresh, Free/paid data visibility and retained record identities: Not run
- Operational deployment/rollback/permissions checks: Not run
- Owner review and date:

No raw tokens, keys, provider credentials, response bodies, real customer data or payment details in the record. The owner still decides commercial activation, RC metadata, promotion and publication after mandatory acceptance.
