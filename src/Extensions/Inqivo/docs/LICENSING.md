# INQ-09D — Licensing and commercial readiness

Owner direction (1 January 2027): Free and Pro; unrestricted local development; offer recurring subscriptions and one-time perpetual licences; on loss of Pro entitlement preserve stored data, hide paid data from ordinary product screens and pause paid automation. Free public forms and submission records remain available. Existing authorized privacy and erasure operations must remain possible, independently of payment.

## Capability catalogue

One package identity and one catalogue for both billing models. INQ-09D.1 implements the package catalogue and typed entitlement evaluation and gates Analytics; INQ-09D.2 adds the scheduled workflow execution gate. INQ-09E.3 integrates the tested [capability catalogue](UMBFY.Umbraco.Inqivo.capabilities.json) into the platform. Owner-approved V1 policy is Hub-connected only for both subscription and one-time perpetual usage; downloadable signed offline keys are explicitly excluded from listing and issuance. A bounded, usable Hub cache remains supported. This is catalogue and issuance eligibility code, not creation of a live product, plan or price. The product remains a non-packable preview until all enforcement and distribution gates pass.

| Stable key | Free | Pro | Current enforcement |
| --- | --- | --- | --- |
| inqivo.forms | Yes | Yes | No licence dependency |
| inqivo.records | Yes | Yes | No licence dependency |
| inqivo.csv-export | Yes | Yes | No licence dependency |
| inqivo.email | Yes | Yes | Existing notification and confirmation opt-in |
| inqivo.form-picker | Yes | Yes | No licence dependency |
| inqivo.privacy | Yes | Yes | Existing independently granted erasure |
| inqivo.crm | No | Yes | Server-side CRM restrictions and independently authorized privacy lookup/erasure |
| inqivo.advanced-workflows | No | Yes | Worker, designer and diagnostics enforced |
| inqivo.webhooks | No | Yes | Worker, designer and diagnostics enforced |
| inqivo.analytics | No | Yes | Server-side analytics access and query gate |

Pro includes all paid keys. Both active paid billing types require every paid key explicitly; configure them on a draft before activation or use Admin quick setup for a whole-package Pro plan. Active Free plans cannot contain paid keys. A missing/null/empty capability list grants only Free in Inqivo, including in portal capability comparisons. The offline licence-key allowlist is independent of catalogue presence. Unknown keys, wildcard grants, unknown states and other package identities grant no paid access. The runtime does not infer a commercial tier from a display name, payment method or maintenance date.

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

## INQ-09D.4 — workflow designer and diagnostics

- Reuse the worker's action policy: confirmation/notification email remains Free; any other registered action requires advanced workflows, and lead/webhook actions additionally require CRM/webhooks respectively. Existing native view/manage/diagnostics grants, site scope and provider validation remain independent. Host/site execution opt-ins are not changed.
- Filter the action catalogue on the server. An existing latest configuration containing any action not entitled (including a mixed or earlier-form-publication version) is hidden as a whole: no action details, IDs, mappings, latest version number or paid host-policy disclosure. It cannot be edited, disabled or replaced by an empty/Free workflow while locked. This protects ordered immutable configuration; after renewal refresh normally. Republishing form fields retains the established non-inheritance rule. A restricted caller also cannot overwrite an undecodable latest configuration.
- Validate requested actions and the latest existing configuration inside the existing form publication fence. Use a detached licence snapshot, rechecking its known expiry immediately before writing; no network inside the transaction. Re-resolve native access and licence before returning ordinary designer or execution data.
- Execution history is filtered by each receipt's exact immutable, validated workflow and form publication *before* computing totals or paging. A mixed execution is hidden completely if even one of its actions is unavailable. Exact execution ID searches return no rows for hidden versions; detail returns not found without exposing metadata or checkpoint contents. Unavailable/corrupt definitions cannot prove eligibility on a restricted plan. Full entitlement retains existing redacted diagnostics for unavailable configurations.
- Without schema/index changes the restricted query decodes at most 128 distinct relevant historical versions (not submissions). If that bound is exceeded, narrow the filters, including a known exact execution ID. The API returns an unavailable/conflict response rather than leaking paid counts or inventing a partial total. The aggregate Analytics workflow panel requires all three workflow-related paid keys because its aggregate cannot exclude mixed versions. Free email execution history remains available.
- Licence loss does not delete or modify workflow definitions, receipts, steps, queued actions or personal data. Previously downloaded browser contents cannot be retroactively withdrawn; refresh/reopen or the next protected request reevaluates access. Public forms, submission acceptance, worker scheduling and erasure behavior are unchanged.

## Remaining enforcement before release

- UI: reflect server decisions with clear Free/Pro messaging; never depend on UI hiding for data access. Recheck renewed entitlements and prove historical data is visible again.
- Ecosystem checkout: shared subscription and perpetual purchase paths have been integrated; the catalogue supports both. Actual isolated Sandbox purchase, renewal/expiry, assignment, replay and refund/revocation acceptance with real installation entitlement transitions is still required. No live product or production pricing is configured by this slice.
- Validation: unit tests cover known/unknown host, local development without Hub, plan expiry, missing/null/empty capabilities, other products, unavailable Hub, catalogue parity and Analytics denial/no-stage-query/renewal. Complete browser and real host verification for Production-like Free, active, expired and renewed plans before V1 packaging. No release or publication authorization.
