# Licensing an installation, end to end

How a site goes from a fresh package install to a licensed one: what the Hub does by itself, what an
operator does in the ops portal, what the customer does in the customer portal, and where the flow
currently stops short.

Pair with [PRODUCTION-DEPLOYMENT-IIS.md](./PRODUCTION-DEPLOYMENT-IIS.md) for standing the platform
up, and [LICENSE-OFFLINE-POLICY.md](./LICENSE-OFFLINE-POLICY.md) for how a licensed site behaves when
it cannot reach the API.

## Where a customer starts

`portal.umbfy.com` opens on the public pricing page (`/pricing`): every active product with its active plans and
prices, no account needed. Choosing a plan leads through sign-up (or sign-in) and email verification to that
product's page, where a free plan, a trial or a paid checkout starts. Publishing a plan in Ops therefore publishes
its price; changes show on the pricing page within a minute. See [ADR-0035](../architecture/adr/0035-ecosystem-public-pricing-route-group.md).

## Two licence paths, and which one you want

| | Online entitlement | Signed offline key |
| --- | --- | --- |
| How the site gets it | Hub polls `GET /api/v1/installations/{id}/licenses` | An operator issues a `UMBFY1.` string, pasted into the site |
| Needs a signing key | **No** | **Yes** — Azure Key Vault, see below |
| Suits | any site that can reach the API | air-gapped or outbound-restricted sites |

`InstallationLicenseDto` carries `Capabilities` deserialised straight from the plan's
`CapabilitiesJson`. No signature is involved, so **a site that can reach the API needs no signing key
at all**. Reach for the offline key only when the site genuinely cannot call out.

Signing is configured by `Ecosystem:LicenceSigning` and, in Production, accepts only
`KeyVaultKeyId`: `PrivateKeyPem` and `PrivateKeyFile` are refused outside development. A host with no
managed identity therefore cannot sign without placing a service-principal secret in a plain-text
settings file, which is why the online path is the one to use wherever it will do.

## 1. The site registers when an administrator connects

Nothing to configure from Hub 1.2.0 on: it ships with `https://api.umbfy.com/` and `https://portal.umbfy.com/`.
`UMBFY:Ecosystem` in appsettings is only needed to point at another platform or to turn the link off:

```json
"Ecosystem": {
  "Enabled": true,
  "BaseUrl": "https://api.staging.example/",
  "PublicPortalBaseUrl": "https://portal.staging.example/"
}
```

A `BaseUrl` that is not absolute HTTPS, or `Enabled: false`, removes the Connect button. The options are read once at
startup, so the app has to restart after a change.

A site sends nothing at startup. When an administrator presses **Connect account**, `UmbfyInstallationRegistrar` posts
to `/api/v1/installations/register` with the Umbraco version, Hub version, environment name and every installed UMBFY
package, and writes the returned identifiers to the file below. (Hub 1.1 and earlier did this at startup, once
`Enabled` was set.) A site nobody connected therefore does not appear in Admin › Installations.

```
umbraco/Data/UMBFY.Hub/ecosystem-install.json
```

Not to `appsettings` — the credential is a secret. The presence of that file is the proof
registration succeeded. Keep `umbraco/` out of every deployment sync, or each deploy re-registers the
site as a brand new installation.

## 2. The customer links it to an organization

Registration does not attach the installation to anyone: it registers with `OrganizationName: null`.
Linking is the activation flow, which the same press of **Connect account** starts
(`POST /api/v1/installations/activation/start`), and the customer completes it from the portal's
Activation page while signed in. Until that is done the installation exists but belongs to nobody,
so no entitlement can reach it.

## 3. The operator builds the catalogue — ops portal

### The quick route: Products → New product

One form creates the product, its first plan and its price together, all active, in a single
request. It asks for what cannot be derived — what you are selling, which package it licenses, the
plan name, how many sites it covers, and how it is paid for — and applies the ordering rules
itself. Codes, SKUs and entitlement types are derived from the names.

The one decision that matters is **how it is paid for**:

| Choice | What it does | What it needs |
| --- | --- | --- |
| Invoiced or internal | No price at all. The portal offers contact rather than checkout; you grant the plan from Licensing → Grant a plan | Nothing. Works today |
| Customers buy it with a card | Creates a **draft** price | A live payment provider before anyone can pay |

The price is deliberately left draft. Publishing it pushes it to the payment provider and is the
step that fails on a platform with no live keys — and **nothing about licensing needs it**. A plan
created this way can be granted immediately either way.

Features are not restricted: the plan licenses the whole package. Open the plan afterwards to limit
it to particular feature keys.

### One-time purchase validation (INQ-09D.5A–C)

Perpetual purchase checkout is enabled for the synthetic Test provider and for **Stripe Sandbox only**
in a Development or Staging host with an existing test key and webhook secret. Production and live
Stripe keys cannot start or fulfil these purchases. No Inqivo product entry, production price, offline
key or payment settings are published by this change.

- Only an active, positive, non-recurring price on a non-manual, non-bundle `PerpetualPurchase` plan
  is eligible. Stripe requires exactly one synced Sandbox provider mapping for the product/price;
  the pending purchase binds that provider price and the checkout session. No subscription or trial.
- Stripe Sandbox uses a single card Checkout item and an idempotency key. Promotion codes, variable
  tax, localized pricing and Stripe-generated invoices are not part of this slice. The billing ledger
  records an internal paid invoice (no fabricated Stripe invoice reference) and the real Sandbox
  payment-intent reference.
- The signed Test completion must match all persisted identities, currency and exact paid amount.
  For Stripe, a fresh signed `checkout.session.completed` or `checkout.session.async_payment_succeeded`
  event is only a trigger: fetch the session with its line items and payment-intent/latest charge
  expanded before opening the database transaction. Require a complete, paid Sandbox session,
  identical identity metadata and exact price/currency/quantity, captured successful payment, and
  no pre-existing refund or dispute. Unpaid or unrelated events do not grant access. An already paid
  session can be fulfilled after its original checkout expiry; a delayed webhook is not a new payment.
- Payment, invoice, purchase completion, one `Purchase` entitlement and activation outbox message
  are committed together. Replays cannot create a second grant or rewrite its ledger. Usage expiry
  remains null; assignment and capacity continue through the existing entitlement flow.
- Finance operators can reserve a full refund for an exact completed Test or Stripe Sandbox
  purchase payment. Partial refunds are rejected before provider calls; an ambiguous outcome keeps
  the same pending reservation and provider idempotency key for recovery. Stripe uses a test key
  and the local purchase/refund identifiers; a fresh signed refund event triggers a GET of the
  refund to confirm its payment, amount, currency, status and reservation before reconciliation.
  Pending or failed refunds do not revoke access. Refunds not initiated through UMBFY (including
  Stripe Dashboard refunds), disputes, partial refunds and live Stripe remain outside this policy.
- A confirmed full refund atomically marks the purchase and invoice refunded and revokes only
  the linked purchase entitlement and its licences; unrelated grants, assignments and customer
  content are retained. Replays cannot grant access again or count the refund twice. Online
  installation plan resolution treats the revoked entitlement as authoritative. Previously cached
  or offline validity remains subject to the existing Hub refresh and offline policy.
- Do not sell these plans yet: live payment verification, external refund and dispute policy,
  manual Sandbox acceptance, customer UX and Inqivo catalogue activation remain release gates.
  No live checkout or actual payment is performed by the automated test suite.

### Portal presentation (INQ-09D.6A)

The existing product and installation checkout paths distinguish recurring and one-time prices;
one-time purchases never offer a trial. Both paths use the existing checkout-return page, which
reports only that the browser returned (or that Test completion was submitted), never that
payment or licence activation succeeded. The API remains the authority for catalogue eligibility,
provider mode, session ownership and confirmed payment.

Plans and purchases uses the existing organization-scoped entitlements and subscription endpoints.
Issued purchase licences, including revoked ones, are listed separately from recurring subscriptions.
The invoices page remains the source for billing amounts and refund records. This is not a complete
purchase ledger: unfulfilled checkout attempts are not listed, and entitlement dates are grant dates,
not provider transaction dates. Admin plan pricing describes the non-recurring interval, and existing
refund forms explain full-refund-only purchase policy. No API contract, database, licensing rules,
permission, catalogue data, price, or live payment configuration changes are made here.

### Purchase management (INQ-09D.6B)

- Customer purchase history is read-only and requires membership of the selected organization:
  GET `/api/portal/v1/organizations/{orgId}/purchases` and `/{purchaseId}`. Finance operators
  use GET `/api/admin/v1/finance/purchases` and `/{id}` under the existing finance policy.
- Lists use stable purchase-ID ordering, 1–100 items per request and bounded skip (0–10,000).
  Detail checks the exact purchase/checkout/invoice/payment/entitlement links; pending or
  expired checkout does not establish failed payment. VerifiedLedger reports recorded evidence,
  not a fresh provider enquiry. Missing or inconsistent completed ledger records require review.
- Portal details expose no checkout URL, provider reference, refund reason, operator identity or
  finance refund target. Pending attempts appear without a paid amount, since the pending price
  is not an immutable transaction receipt. Confirmed ledger supplies the amount and currency,
  invoice and refund status; linked purchase entitlement supplies access status.
- Finance detail offers full refund only for a matching completed, unrefunded purchase with
  a supported Test or Stripe Sandbox provider, no reserved refund and linked entitlement.
  On submit the Admin page reloads the target and passes the exact full amount to the existing
  finance refund endpoint, which independently validates and reserves the operation.
  Pending refund recovery remains through the existing finance workflow; no new refund
  operation, provider call on read, schema, permissions, or live activation has been added.

### Stripe Sandbox acceptance (INQ-09D.7A)

Use the [operator acceptance runbook and read-only verifier](STRIPE-SANDBOX-PURCHASE-ACCEPTANCE.md)
to compare actual Sandbox checkout/refund objects with the customer and finance purchase ledger,
perpetual entitlement and linked licence at each phase. Offline verifier tests do not establish real
provider acceptance. Keep live purchases disabled and record the real evidence before promotion.

### The long route: Commerce → Products, then Plans

Each piece separately, which is what you want when editing an existing product:

1. **Product.** Its package id must match exactly what the Hub reports, e.g.
   `UMBFY.Umbraco.StarterKit`. A mismatch produces a product nothing will ever match against.
2. **Plan**, with its capabilities. These are the feature keys the package checks at runtime.
3. **Price**, published. A paid plan cannot activate without a usable price — see
   `Plan_Activate_Fails_Without_Usable_Price_For_Paid_Subscription`. Note "usable" means Draft or
   Active: a plan activates without the price ever being published.

### Capability keys

The Starter Kit publishes its catalogue to
`src/Ecosystem/UMBFY.Ecosystem.Application/Catalog/UMBFY.Umbraco.StarterKit.capabilities.json`,
generated from the package itself so the plan editor and the runtime cannot drift:

```
UMBFY_UPDATE_GENERATED=1 dotnet test \
  src/Extensions/StarterKit/tests/UMBFY.Umbraco.StarterKit.Tests --filter PortalCapabilityCatalog
```

42 keys: 7 core and 35 sellable. Core keys are available whatever the plan — the blank kit, the
neutral theme, layout, forms, hero, text section and site map — so a site with no licence still
renders. The sellable 35 group as Blocks (25), Modules (2), Looks (4) and Starter kits (4).

**Content Studio ships one too** (6 keys, 1 core); see [its licensing page](../packages/ContentStudio/LICENSING.md). So does
**Site Transfer** (8 keys, 5 core); see [its licensing page](../../src/Extensions/SiteTransfer/docs/licensing.md). Plans for
Hub, MediaOrder, Collaboration or ContentGuard have no generated key list to pick from.

## 4. The entitlement reaches a site

An entitlement is capacity, not a licence. A site is licensed only once the entitlement is
*assigned* to it. That second step is where sites are most often left unlicensed, so the platform
takes it by itself wherever the answer is not in doubt.

**Assignment happens automatically** when an organization's unlicensed sites fit inside the
entitlement's remaining capacity. One site and a one-site plan needs no action at all. It runs from
the `EntitlementActivated` outbox message, so it covers every way an entitlement appears —
checkout, trial, payment webhook, operator grant and reconciliation — and again when a site is
connected later, so buying before connecting and connecting before buying both end licensed.

It never guesses. With more candidate sites than free places it assigns nothing and the portal asks
the customer to choose, because capacity spent on the wrong site is worse than capacity they still
have to place. A site already covered for that product is not a candidate, so a second plan does not
consume a place on a site that is licensed already.

The customer can still assign and unassign by hand on **Licenses** in the portal
(`POST /api/portal/v1/orgs/{orgId}/entitlements/{entitlementId}/assignments`). Where only one site
could take the plan, that page offers it as a single button naming the site rather than a dropdown.

### Free plans

A plan with billing type **Free** needs no price, checkout or assignment. Every website that is linked to an account and
reports the product's package gets it by itself, when it is linked and otherwise with its next heartbeat
(`FreePlanService`). One free entitlement per account covers any number of websites.

- **Set it up:** Commerce › Plans › add a plan with **Free**, tick its features, fill in **Limits per website** (for
  example `content-studio.pages = 5`), activate.
- **No number is fixed in code.** Limits, and the number of sites of a paid plan (**Plan details › Sites included**), can
  be changed on the plan at any time. A changed limit applies at once to every website on the plan. More sites also reach
  customers who already have the plan; fewer apply to new customers, and to others from their next payment.
- **Buying later:** the website keeps its free licence and the bought one counts while it can be used
  (`InstallationPlanResolver`). When the bought plan ends, the website is back on Free, with the pages it had used.
- **Suspending** the free entitlement of an account sticks: heartbeats do not add it again.
- **Who uses it:** Admin › **Usage** shows the websites per package (paid, free, no licence, not linked) and those that
  used at least 80% of a limit.

Subscriptions themselves are **not** created by an operator: the customer checks out
(`POST /api/portal/v1/orgs/{orgId}/checkout`). Operators can revoke, suspend, resume and reconcile
an existing licence, grant a plan outright, and issue an offline key. They cannot originate a
subscription.

## 5. The site picks it up

With the defaults in `UmbfyEcosystemOptions`:

| | Default |
| --- | --- |
| Heartbeat reporting installed versions | 6 hours (minimum 1) |
| Licence evaluation cache | 15 minutes |
| Update check cache | 3 hours |
| Offline grace for an already-validated licence | 72 hours |

So a plan change, suspension or new assignment reaches a site within about a quarter of an hour, and
an API outage does not break a licensed site for three days.

## The gap: you cannot subscribe in Production without Stripe

This is the step that currently stops a fresh platform, and no amount of catalogue work gets past it.

- A real checkout needs a working payment provider. `Ecosystem:Commerce:Provider` must not be `Test`
  in Production, and `StripeSecretKey` must not be an `sk_test_*` key: both are refused at startup.
- The test completion endpoint, `POST /orgs/{orgId}/checkout/{id}/complete-test`, throws unless
  `Provider` is exactly `Test` — which Production refuses.
- There is no zero-price or free-plan path that bypasses checkout.

So in Production with no live Stripe keys: **no subscription, therefore no entitlement, therefore
nothing to assign, therefore no licence.** Note that `Ecosystem:Hosting:CommerceEnabled` does not
change this — it is read only by `ProductionStartupValidator` and is not a runtime feature flag.

Three ways through, in order of preference:

1. **Activate Stripe.** The real path, and the only one that also lets you take money.
2. **Run the API as `Staging` while validating.** Outside Production the `Test` provider is
   permitted, so `complete-test` works and the whole chain can be exercised. Staging keeps secure
   cookies, HSTS, HTTPS redirection and production rate limits; it downgrades the commerce and email
   gates from refusals to warnings. It needs `appsettings.Staging.json` on the site — without it the
   host silently falls back to `appsettings.json`, which points at SQLite and localhost.
3. **Issue a signed offline key** from ops → Licensing → Keys. This skips checkout entirely, but
   needs licence signing configured, so it is unavailable on a host without Key Vault.

Or sidestep it: **Licensing → Grant a plan** gives an organization an entitlement directly, with no
payment provider and no signing key. That is the route for an invoiced deal, a comped partner or one
of our own sites, and it is how a site gets licensed before Stripe is live. The customer still
assigns the entitlement to an installation from their portal.

## Issuing an offline licence key, step by step

Only for a site that cannot reach the API. A site that can reach it needs none of this — grant an
entitlement and assign it, as above.

The screen is **Licence keys** in the ops portal's left-hand navigation. It holds the issue form
itself; there is no separate "create licence" page to find. The form appears only once both
prerequisites below are met, which is why the page can look empty.

**1. Configure signing on the API.**

```json
"Ecosystem": {
  "LicenceSigning": {
    "KeyId": "umbfy-starterkit-2027-1",
    "KeyVaultKeyId": "https://<vault>.vault.azure.net/keys/umbfy-starterkit-2027-1"
  }
}
```

Restart the API afterwards: the options bind at startup. **Production accepts `KeyVaultKeyId` only** —
`PrivateKeyPem` and `PrivateKeyFile` are refused outside Development, so a host with no Key Vault
cannot issue offline keys at all. Signing then reads `Ready` with the key id shown.

`KeyId` is what packages recognise the public key by, so it must match a public key the installed
packages ship. Picking it is a release decision, not configuration — see
[the Starter Kit licensing doc](../packages/StarterKit/LICENSING.md).

**2. Have a product whose package id ships a capability catalogue.**

A plan is offered in the form only when it is Active *and* its product's package id has a catalogue:

```csharp
IReadOnlyList<AdminCapabilityOptionDto> catalog = PackageCapabilityCatalog.For(row.product.PackageId);
if (catalog.Count == 0)
{
    continue; // offline keys are for products that license features per plan
}
```

Catalogues are embedded resources keyed by exact package id, one per package, under
`UMBFY.Ecosystem.Application/Catalog/`. Today only `UMBFY.Umbraco.StarterKit` ships one, so a product
with any other package id will never be offered however many features its plan has. The page lists
the qualifying package ids rather than leaving it to be guessed.

So: create the product with that package id, activate it, create a plan, activate the plan.

**3. Issue.** Pick the plan, name the customer, list the production domains one per line, optionally
list staging hosts, optionally set an expiry, and submit. The page then shows the licence id and the
`UMBFY1.` string.

**4. Deliver it.** The customer pastes it into the Starter Kit licence dashboard, or sets
`Umbfy:StarterKit:Licence:Key`. **Send only the key string.** The private key never leaves the
signing host.

## When nothing reaches the site

Work down this list; each step rules out everything above it.

1. **Does `ecosystem-install.json` exist?** No → registration never happened. Check `Enabled`,
   `BaseUrl` (absolute HTTPS), and that the app restarted after the settings changed.
2. **Is the installation linked to an organization?** An unlinked installation can hold no
   entitlement.
3. **Does the product's package id match what the Hub reports?** An exact string match.
4. **Is the entitlement assigned to this installation**, rather than merely existing on the
   organization? Assignment is normally automatic; it is deliberately skipped when the organization
   has more unlicensed sites than the plan has free places, and the portal then asks which to use.
5. **Has the cache expired?** Up to 15 minutes for a licence change to land.
6. **Does the plan actually grant the capability** the feature checks? A core key works unlicensed
   and proves nothing about the plan.
