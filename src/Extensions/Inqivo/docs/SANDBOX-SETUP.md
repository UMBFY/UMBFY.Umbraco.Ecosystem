# INQ-09E.5 — Local Stripe Sandbox setup

Operator-only, disposable local setup. This starts three real platform applications; it
does not create a Stripe account, publish a product, start a checkout, trigger a payment,
issue a refund or change production. Local startup and offline tooling tests are not
commercial acceptance. The one-time Stripe path is intentionally Sandbox-only.

## 1. Prerequisites

- Use a full checkout of the reviewed `feature/inqivo` integration history on a private
  development machine (Windows recommended) or an isolated VM, with the .NET SDK pinned
  in `global.json` and Python 3.10+. Use a private OS account and its private temporary
  directory, not a production service account or shared machine. Do not copy a production
  database, Hub connection file, appsettings, data protection keys or signing credentials.
- Create/select a **separate Stripe Sandbox** for this acceptance. Install Stripe CLI
  and authenticate to that Sandbox locally. Use only the Sandbox's test secret and
  publishable keys. A restricted read-only test key is suitable for the separate
  purchase verifier, not the application's checkout key.
- Prepare the normal trusted local ASP.NET Core HTTPS certificate. On a disposable
  Windows developer account, run `dotnet dev-certs https --trust`; explicitly approve
  only the expected local development certificate. Do not disable certificate or host
  validation. Hub requires HTTPS even on this isolated platform.
- Stop any application using loopback ports 15088, 15089, 15175 or 15195. Do not put
  the launcher behind a proxy, IIS, a public tunnel or a public listener.

From the repository root:

```powershell
python scripts/validation/InqivoSandbox/launch.py
```

Preflight checks the complete source checkout, selected SDK, development certificate
presence and loopback port availability. It does not ask for credentials, contact Stripe
or launch services. This is not a certificate trust or payment connection test.

## 2. Forward genuine Sandbox webhooks

In a separate private terminal, select the correct Sandbox account in Stripe CLI. Do
not use live mode. Start forwarding only to the disposable loopback receiver:

```powershell
stripe listen --events checkout.session.completed,checkout.session.async_payment_succeeded,customer.subscription.created,customer.subscription.updated,customer.subscription.deleted,invoice.created,invoice.finalized,invoice.paid,invoice.payment_failed,invoice.voided,payment_intent.succeeded,payment_intent.payment_failed,refund.created,refund.updated,refund.failed --forward-to http://127.0.0.1:15088/api/ecosystem/v1/payments/webhook
```

Use the signing secret printed locally by **this** forwarding session. Do not copy
it into chat, the repository, shell history, tickets, screenshots or the acceptance
record. Do not trigger test events or complete checkout until all services are ready
and the correct Sandbox is confirmed. Do not use invented events or the simulated
Test provider to prove real Stripe acceptance. Follow the provider's supported replay
options for the original event; do not create a second payment or refund.

## 3. Start isolated API, Portal and Admin

From the repository root, in an interactive private terminal:

```powershell
python scripts/validation/InqivoSandbox/launch.py --run
```

The launcher builds local release outputs into a **new** private OS temporary folder,
removes copied appsettings from those outputs (not the checkout), and prompts without
echo for the test secret key, forwarding signing secret, test publishable key and a
new disposable Admin password (16+ characters). Do not provide live keys; the launcher
checks test-key format before starting the services. It cannot verify whether the
secret, publishable key and CLI session are from the same Sandbox; confirm that
yourself. Nothing confidential is passed on a command line, written to a configuration
file or printed. The API child receives credentials in its process environment only;
Portal and Admin do not receive them. A process environment is not a secret vault: use
only the private disposable account and do not share dumps or process diagnostics.

| Service | URL |
| --- | --- |
| API (Hub and server-side clients) | `https://localhost:15089/` |
| API (local webhook forwarder and verifier only) | `http://127.0.0.1:15088/` |
| Customer Portal | `https://localhost:15175/` |
| Operator Admin | `https://localhost:15195/` |

These are loopback listeners only. Staging permits a real test key without the
Development catalogue/demo operator defaults. Each launch creates a new SQLite
database, attachments and backups under the fresh API directory, independent portal
and admin JWT secrets, no demo customers or demo plans, no production licence signing,
and a bootstrap operator (`sandbox-admin@example.invalid`). The normal hosted
outbox/dunning services remain active. Portal and Admin use ASP.NET Core's default
non-production Data Protection under the private OS account; this is not a key-ring
isolation, restart, backup or production deployment test. The Development email sink
writes the last synthetic email to `umbfy-dev-email-last.txt` in the printed private
temporary directory; inspect the verification link locally and promptly (later email
can replace it). Never upload that file or use real customer email. No SMTP delivery.

The launcher reports readiness for all three services using bounded loopback-only
requests without redirects or proxies and with normal HTTPS certificate validation.
This only proves the local platform started. It deliberately does not capture service
output, which may contain test payment/customer information. If startup fails,
investigate on the private machine with sanitized diagnostics; no raw responses,
process environments or logs in issues. A separate ordinary local build can diagnose
a compile failure without payment credentials.

Each launch is a fresh run. **Keep the launcher and the matching Stripe CLI listener
running throughout the acceptance journey.** Ctrl+C stops the launched processes;
the private directory is retained for authorized review. The tool does not resume
a prior run or automatically delete it. A restart/loss of the process invalidates
the current acceptance session; the production-like operational recovery gate is
separate. Stop the listener first at the end of testing.

## 4. Configure the disposable catalogue

1. Open Admin and sign in with the new password. Under Commerce → Payment providers
   confirm **Stripe / Test**, configured secret and webhook, and run Test connection.
   This is configuration/connectivity evidence only, not proof of payment.
2. Use Admin quick setup or draft catalogue controls to create **Inqivo**
   (`UMBFY.Umbraco.Inqivo`), one Free plan, one monthly subscription Pro and one
   perpetual purchase Pro. Use owner-selected disposable test amounts/currency,
   not production pricing. Publish/sync only to the verified Sandbox. The active
   paid plans must explicitly include `inqivo.crm`, `inqivo.analytics`,
   `inqivo.advanced-workflows` and `inqivo.webhooks`. Free cannot include these keys.
3. Create separate synthetic customer organizations and installations for subscription
   and lifetime journeys. Create distinct Finance and Support-only operator identities
   for the purchase verifier and a separate foreign organization for negative checks.
   Confirm no other paid grant can mask Free fallback.

## 5. Connect actual Umbraco hosts

Use fresh isolated project-reference or internal packaged Umbraco 17 and 18 hosts
(see [internal package validation](INTERNAL-PACKAGE.md)), with their own databases and
fresh credentials. Repeat with Starter Kit enabled as well as standalone Inqivo.
Do not reuse a live site's files or existing installation identity; the Hub's normal
default API points at the real platform, so set the override **before** boot or
connection. Use the normal activation journey, not direct database changes.

Set the following on each **disposable** Umbraco host:

```json
{
  "UMBFY": {
    "Ecosystem": {
      "Enabled": true,
      "BaseUrl": "https://localhost:15089/",
      "PublicPortalBaseUrl": "https://localhost:15175/"
    }
  }
}
```

The **Umbraco website's** trusted canonical application URL must be its actual
production-like local address, not the above API/Portal URL or a development-class
host (localhost, loopback, *.local, *.test, *.localhost). For example, an operator
can map unique reserved example hostnames to the local test machine, with an
appropriate locally trusted certificate for each hostname, configure the actual
Umbraco canonical URL and host bindings, and confirm Hub registration classifies
them as production. Do not route requests to someone else's domain or disable TLS
verification. Do not change the licensing policy to force a test result.

Confirm actual Free gating in Inqivo before any purchase. If Pro works before
payment because the host is classed as development, stop: the acceptance is invalid.
Check native admin site-root access; do not bypass existing permissions. Keep real
email/webhook workflow destinations off and use explicitly scoped synthetic actions
only. For queued work prove eligibility and fencing without real third-party
side effects. Wait for actual Hub licence refresh (normally up to the configured
15-minute cache interval) after payment or loss; do not patch the cache or the
entitlement tables.

## 6. Execute and record acceptance

Follow [commercial acceptance](COMMERCIAL-ACCEPTANCE.md) for pending, paid,
subscription renewal/failure/recovery and effective cancellation, lifetime
payment/refund/replay, retained paid records and privacy-only access. Use the
[read-only shared purchase verifier](../../../../docs/ecosystem/STRIPE-SANDBOX-PURCHASE-ACCEPTANCE.md)
with `--api http://127.0.0.1:15088` for the perpetual phases. The verifier does not
cover recurring subscriptions; use the actual signed event, Admin subscription
ledger, linked installation and Hub refresh evidence for that path. Stripe test
clock progression alone does not advance the platform's real UTC dunning clock.
If grace/renewal timing cannot be observed, record the specific phase as Not run;
do not change host time or insert synthetic ledger states to pass. No live
payments or production one-time purchase activation are authorized.

For each channel/provider record the commit, actual mode, event/ledger and Hub
result, redacted retained-data and unrelated-package observations, pass/fail/not run
and operator/date using the existing acceptance template. No raw payment responses,
tokens, ids, email messages or test passwords in the record. Revoke disposable
sessions, keys and CLI access where appropriate; inspect and delete only the
approved disposable runtime directory and test host data after acceptance.

Offline launcher regression tests (no SDK, credentials or network needed):

```powershell
python -m unittest discover -s scripts/validation/InqivoSandbox -v
```

Neither the launcher tests nor a ready local environment prove real payment or
licence acceptance. The gate remains **Not run** until the owner completes and
reviews the actual journeys.
