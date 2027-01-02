# INQ-09D.7A — Stripe Sandbox purchase acceptance

A repeatable operator gate for the shared perpetual purchase path. This is **not** a live
commerce release or proof that a real payment has succeeded. The offline tests exercise the
verifier with synthetic responses; the following acceptance must be executed against an actual
Stripe Sandbox before promotion. Inqivo catalogue activation, recurring subscription lifecycle,
retention and clean packaged Umbraco 17/18 hosts remain separate gates.

## Isolate the environment

- Use a disposable Development or Staging Ecosystem API, Portal, Admin and database. Do not use
  production data, domains, keys, accounts, payment methods or live endpoints. Record the tested
  commit and database provider. Start from an empty commerce dataset (at most 100 purchases).
- Configure the API using local secrets / environment: `Ecosystem__Commerce__Provider=Stripe`,
  `Ecosystem__Commerce__StripeSecretKey` (a test-mode secret key), and
  `Ecosystem__Commerce__StripeWebhookSecret` (the signing secret for this Sandbox destination).
  Configure the existing public API and Portal base URLs for the disposable environment.
  Keep external notifications disabled or confined to a disposable sink.
- In the Stripe Sandbox, configure or forward signed webhook delivery to the isolated API's
  `/api/ecosystem/v1/payments/webhook` endpoint. Use the signing secret for the actual destination
  or local forwarder, not a different endpoint's secret. Enable
  `checkout.session.completed`, `checkout.session.async_payment_succeeded`,
  `refund.created`, `refund.updated`, `refund.failed` as applicable to the test events.
  Do not use generic invented checkout events: the current provider verifies persisted session
  identity and fetches current provider state.
- Admin → Commerce → Payment providers must show Stripe in Test mode with its secret and webhook
  configured. "Connected" means configuration is present; it is not sufficient proof of payment.
  Use the existing sandbox connection test if needed.
- In the disposable catalogue, create/activate a test product and a non-bundle, non-manual
  `PerpetualPurchase` plan with one installation allowance and a positive one-time price.
  Publish/sync the price to Stripe Test mode, verify a single correct one-time provider price,
  and record its expected exact amount (minor units) and currency. Do not publish Inqivo or
  change commercial plans on the real platform. Use a disposable compatible package identity
  for this shared commerce gate.
- Create two distinct test Portal users/organizations with no cross-membership and no
  subscriptions. The purchasing organization must have no pre-existing purchase grants.
  Connect one disposable installation that reports the test product. Keep this installation
  throughout the test; do not manually delete or unassign its licence after purchase.
  Use separate test Finance (or SuperAdmin) and Support-only Admin identities.

## Read-only verifier

Requires Python 3.10+ (standard library only). Run beside the isolated API on a numeric loopback
address, for example `http://127.0.0.1:5088`. HTTPS loopback is also supported with normal
certificate verification; do not disable TLS verification. The verifier rejects redirects,
does not use proxies, bounds response size and timeout, and only issues GETs to the declared
loopback origin and fixed `https://api.stripe.com/v1`. It requires a test-mode Stripe session
and key; it cannot create checkout, complete payment, trigger events, assign licences, or refund.

Obtain short-lived API access tokens for the disposable identities via the existing portal/admin
login APIs in a local test client or secret store. Do not copy session cookies, refresh tokens,
or secrets into chat, PRs, command arguments, shell history, screenshots or logs.
Supply these five distinct values to the verifier process privately, using the local shell's
hidden prompt or your local secret manager:

| Environment variable | Value |
| --- | --- |
| `UMBFY_SANDBOX_PORTAL_TOKEN` | Purchasing organization user's Portal bearer access token |
| `UMBFY_SANDBOX_FOREIGN_TOKEN` | Other organization user's Portal bearer access token |
| `UMBFY_SANDBOX_FINANCE_TOKEN` | Finance operator's Admin bearer access token |
| `UMBFY_SANDBOX_SUPPORT_TOKEN` | Support-only operator's Admin bearer access token |
| `UMBFY_SANDBOX_STRIPE_READ_KEY` | Prefer a restricted **test** key with read access to Checkout Sessions, Payment Intents, Charges, Prices and Refunds; alternatively a Sandbox test secret key |

Only test keys with the expected prefix are accepted. Never supply live credentials, even
temporarily. Revoke disposable sessions and restricted keys after acceptance. No raw
responses, account details, tokens, provider IDs or amounts are printed by the verifier.
Failures emit a constant diagnostic; investigate privately, never dump the response.

Use the exact synthetic purchase ID from the customer purchase detail URL and its associated
Stripe test Checkout Session ID from the Sandbox dashboard (ID only, NOT URL), plus the known
organization IDs and installation ID. All phases must use the same purchase, session, expected
amount/currency and installation. Example placeholders (replace with local disposable values):

```bash
python3 scripts/validation/EcosystemSandboxPurchase/verify.py \
  --api http://127.0.0.1:5088 --phase pending \
  --organization "$QA_ORG_ID" --foreign-organization "$QA_FOREIGN_ORG_ID" \
  --purchase "$QA_PURCHASE_ID" --session "$QA_STRIPE_SESSION_ID" \
  --installation "$QA_INSTALLATION_ID" --amount-minor 1200 --currency GBP
```

For the other two phases repeat the same command with `--phase paid` or `--phase refunded
--refund "$QA_STRIPE_REFUND_ID"`. The refund ID comes from the Sandbox dashboard and is required
only for the refunded phase. On Windows use the same arguments in PowerShell, substituting your
local PowerShell variables and line-continuation syntax.

## Acceptance journey

| Step | Operator action | Required result / evidence |
| --- | --- | --- |
| 1. Pending | Start one-time checkout from the customer Portal; leave the Sandbox Checkout open and unpaid. Open customer Purchases in another tab; don't use the return page as success proof. | Run `pending`: open unpaid Sandbox Checkout, one exact amount/price, no ledger, grant or refund target; customer/finance detail agree. No new subscription. |
| 2. Confirm | Complete the actual Sandbox Checkout with Stripe's documented **test** payment method (never real card details), let the signed event converge; wait for the existing outbox to assign the one site, or assign through Licences if needed. | Run `paid`: one verified invoice/payment and perpetual purchase-source grant, no usage expiry or subscription, one Active installation licence, exact full refund target; Stripe session, intent and captured charge agree. Show customer Purchases and Admin Finance purchase detail privately. |
| 3. Replay payment | Resend the exact successful Sandbox event using the provider's supported redelivery mechanism so it is freshly signed. Do not create a second payment. | Run `paid` again. In the isolated Admin records and provider dashboard, compare the exact same purchase, invoice, grant, licence and payment identities; no additional payment or entitlement. |
| 4. Refund | From Admin → Finance → Purchases → the exact purchase detail, submit its existing full refund control **once** with a synthetic reason. | Refund must be for the original amount. If pending/ambiguous, do not issue again in Stripe or Admin; see the refund runbook. No revocation until confirmed. Once both systems converge, run `refunded`: verified full refund, single Succeeded refund, same purchase and grant now Revoked, same linked licence Revoked, no second refund target, Stripe refund metadata matches purchase and reserved refund. |
| 5. Replay refund | Resend the exact Sandbox refund notification with a fresh signature. Do not create another refund. | Run `refunded` again; verify identities are unchanged and no duplicate refund, ledger row or unrelated revocation. |
| 6. Site check | In the connected disposable host, wait for actual Hub licence cache refresh. Check the relevant paid feature is no longer available on a production-like (non-development) hostname, and unrelated package features and retained records remain intact. | Record observed access and retained-data checks separately; the verifier checks API grant/linked licence projections, not Umbraco runtime or actual record retention. Keep all production settings unchanged. |

Each run also checks anonymous denial, foreign-organization list/detail isolation, purchase-ID
substitution, Portal/Admin authentication separation, Support-only finance denial and exact
customer/finance projections. The tool assumes a fresh single-purchase customer and a single
installation; no claim is made for existing organizations with other purchase history, multiple
installations, partial refunds, subscription renewals, disputes or out-of-band refunds.

If a phase fails, stop and investigate that isolated test. A failure or pending state is not
evidence of a successful payment or refund. Do not bypass the webhook or use the Test provider's
completion endpoint, directly edit the ledger, manually revoke unrelated licences, or change a
production setting to make the test pass. See [payment failures](../runbooks/payment-failures.md),
[webhook failures](../runbooks/webhook-failures.md) and [refund problem](../runbooks/refund-problem.md).

## Evidence to retain (redacted)

| Evidence | Result |
| --- | --- |
| Commit, date/time UTC, OS, API/Portal/Admin environment, database provider | Not run |
| Pending verifier, real Sandbox completed payment, paid verifier | Not run |
| Exact-identity payment replay and second paid verifier | Not run |
| Admin full refund, actual Sandbox refund, refunded verifier | Not run |
| Exact-identity refund replay and second refunded verifier | Not run |
| Host paid-access/revocation/retained-data and unrelated-package check | Not run |
| Redacted screenshots of customer and finance views and provider event status | Not run |
| Operator decision, deviations and unresolved failures | Pending |

Retain only the redacted result and necessary non-secret evidence in the reviewed PR or private
acceptance record; never upload Stripe responses, authentication details, checkout URLs or
payment/customer data. Repeat on the supported database provider(s) selected for release.
Local verifier tests do not substitute for real Sandbox delivery or acceptance sign-off. A
successful run is not approval for live payments, release, deployment or catalogue publication.

Offline verifier regression tests (no credentials or network):

```bash
python3 -m unittest discover -s scripts/validation/EcosystemSandboxPurchase -p 'test_*.py' -v
```
