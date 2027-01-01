# INQ-09D — Licensing and commercial readiness

Owner direction (1 January 2027): Free and Pro; unrestricted local development; offer recurring subscriptions and one-time perpetual licences; on loss of Pro entitlement preserve stored data, hide paid data from ordinary product screens and pause paid automation. Free public forms and submission records remain available. Existing authorized privacy and erasure operations must remain possible, independently of payment.

## Capability catalogue

One package identity and one catalogue for both billing models. INQ-09D.1 implements the package catalogue and typed entitlement evaluation and gates Analytics; INQ-09D.2 adds the scheduled workflow execution gate. The tested [candidate catalogue](UMBFY.Umbraco.Inqivo.capabilities.json) stays in the package documentation until the platform integration is reviewed: the current embedded platform catalogue automatically exposes offline licence-key issuance for catalogued products, while Inqivo currently resolves only Hub-connected licences. Do not advertise or issue unsupported offline keys. The product remains a non-packable preview until all enforcement and distribution gates pass.

| Stable key | Free | Pro | Current enforcement |
| --- | --- | --- | --- |
| inqivo.forms | Yes | Yes | No licence dependency |
| inqivo.records | Yes | Yes | No licence dependency |
| inqivo.csv-export | Yes | Yes | No licence dependency |
| inqivo.email | Yes | Yes | Existing notification and confirmation opt-in |
| inqivo.form-picker | Yes | Yes | No licence dependency |
| inqivo.privacy | Yes | Yes | Existing independently granted erasure |
| inqivo.crm | No | Yes | Server-side CRM restrictions and independently authorized privacy lookup/erasure |
| inqivo.advanced-workflows | No | Yes | Worker enforced; designer and diagnostics pending |
| inqivo.webhooks | No | Yes | Worker enforced; designer pending |
| inqivo.analytics | No | Yes | Server-side analytics access and query gate |

Pro includes all paid keys. When the catalogue is integrated, portal plans must explicitly include the paid keys; null/empty capability lists grant only Free in Inqivo. Unknown keys, wildcard grants, unknown states and other package identities grant no paid access. The runtime does not infer a commercial tier from a display name, payment method or maintenance date.

The shared Hub licence context provides the installation's current usable entitlement. Expiry of a cached entitlement is checked again locally against ValidUntil, including stale grace results whose validity date is past. The existing bounded offline cache can supply a usable, unexpired licence; unavailability with no usable licence falls back to Free. An active perpetual licence has no usage expiry; any update/support window is separate and must not be mapped to the usage expiry. Purchase fulfillment, maintenance/version eligibility, activation limits, pricing and any production catalogue publication remain separate decisions and implementation work.

## Development hosts

Use the existing shared development host classification (localhost, loopback, *.localhost, *.local, *.test). For production-like local hosts and background processing set the trusted Umbraco application URL to the actual local URL:

```json
{
  "Umbraco": {
    "CMS": {
      "WebRouting": {
        "UmbracoApplicationUrl": "https://localhost:44300/"
      }
    }
  }
}
```

For an interactive Development environment with no configured application URL, a recognised local request host also qualifies. A request Host header alone never grants Pro on a Production environment, and a configured production URL cannot be overridden by a localhost request. Unknown background host context fails closed for paid operations. Do not configure a local application URL on a public installation; the configured URL must reflect the actual canonical address. No native permission or site-root access bypass.

## INQ-09D.2 — scheduled execution contract

- Known native notification/confirmation actions remain Free and retain explicit host/site opt-in. A site with only executable email does not ask the Hub for a licence; public rendering and submission acceptance never call the entitlement resolver.
- Other registered executable actions require `inqivo.advanced-workflows`; `create-lead` additionally requires `inqivo.crm`, and `webhook` additionally requires `inqivo.webhooks`. A declaration or paid key alone never makes an action executable.
- Check available entitlement in the existing bounded claim predicate, before updating the outbox lease or attempt ledger. Free/expired work waits in place, including later steps blocked by an earlier paid step. No skipping/reordering, no data deletion, no new attempt while the action is unavailable.
- Re-resolve entitlement after a paid claim, then check the detached snapshot's known expiry at the fenced operation immediately before a metadata action, CRM creation or webhook reservation. No remote calls inside the form transaction. If denied before any side effect, release only the current unstarted claim under its verified token and restore the previous attempt count; preserve earlier crash/retry attempts. An expired/lost lease cannot be rewritten by its stale owner.
- A committed external-dispatch reservation remains the irreversible boundary. In-flight delivery may finish; an abandoned or ambiguous reservation is terminal unknown even when the plan is unavailable. Never resend or refund such a reservation.
- After renewal the same immutable workflow receipt becomes eligible again; existing site/host policy, provider registration, erasure, order, bounded paging and fencing checks remain authoritative.

## INQ-09D.3 — CRM entitlement and privacy-only access

- Ordinary contact/lead browsing, details, search, activity, submissions, notes, assignee directory, work, and mutations require the CRM entitlement and existing site-scoped grants. The API checks current entitlement before operations and before returning CRM data. Access status exposes only permission/entitlement flags; authorized site selection remains available.
- Free or expired users with existing lead deletion access can select Privacy lookup or Deletion history. Exact known record ID or exact contact email (POST, no-store) returns record kind, identifiers, concurrency tokens and note parent identifier only. No names, email, contact fields, statuses, notes, activity, assignment, or submission data. No wildcard, general search, counts or pagination. Results are bounded to 25 per kind for email and linked leads; if truncated, erase confirmed records and repeat. The email comparison is case-insensitive and checked against the stored email even when a database collation is less strict.
- Lookup and erasure preserve native section, root and independent deletion grants. Existing revision checks, source ownership and linked-record restrictions still apply; a workflow-owned record must be erased through its authorized source submission. A contact with linked leads requires those leads to be erased first. Explicitly confirm each erasure. An unlicensed note erasure returns 204 with no CRM response. No data is deleted by expiry itself.
- Refresh the workspace after licence renewal to see retained data again. No new schema, permissions, payment, retention or package publication in this slice.

## Remaining enforcement before release

- Workflows: the scheduled worker now checks entitlements before claiming, after claiming and at the fenced side-effect boundary. The designer and diagnostics must still hide paid workflow details and refuse paid publishing. Free native email configuration remains a separate designer enforcement concern. See the execution contract above.
- UI: reflect server decisions with clear Free/Pro messaging; never depend on UI hiding for data access. Recheck renewed entitlements and prove historical data is visible again.
- Ecosystem checkout: current shared billing type supports PerpetualPurchase, but subscription checkout is not proof of one-time payment fulfillment. Separate reviewed purchase, assignment, refund/revocation and perpetual licence issuance tests are required. No new payment provider or commercial settings in this slice.
- Validation: unit tests cover known/unknown host, local development without Hub, plan expiry, missing/null/empty capabilities, other products, unavailable Hub, catalogue parity and Analytics denial/no-stage-query/renewal. Complete browser and real host verification for Production-like Free, active, expired and renewed plans before V1 packaging. No release or publication authorization.
