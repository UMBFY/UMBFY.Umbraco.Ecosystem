# INQ-09D — Licensing and commercial readiness

Owner direction (1 January 2027): Free and Pro; unrestricted local development; offer recurring subscriptions and one-time perpetual licences; on loss of Pro entitlement preserve stored data, hide paid data from ordinary product screens and pause paid automation. Free public forms and submission records remain available. Existing authorized privacy and erasure operations must remain possible, independently of payment.

## Capability catalogue

One package identity and one catalogue for both billing models. This slice implements the package catalogue and typed entitlement evaluation and gates Analytics. The tested [candidate catalogue](UMBFY.Umbraco.Inqivo.capabilities.json) stays in the package documentation until the platform integration is reviewed: the current embedded platform catalogue automatically exposes offline licence-key issuance for catalogued products, while Inqivo currently resolves only Hub-connected licences. Do not advertise or issue unsupported offline keys. The product remains a non-packable preview until all enforcement and distribution gates pass.

| Stable key | Free | Pro | Current enforcement |
| --- | --- | --- | --- |
| inqivo.forms | Yes | Yes | No licence dependency |
| inqivo.records | Yes | Yes | No licence dependency |
| inqivo.csv-export | Yes | Yes | No licence dependency |
| inqivo.email | Yes | Yes | Existing notification and confirmation opt-in |
| inqivo.form-picker | Yes | Yes | No licence dependency |
| inqivo.privacy | Yes | Yes | Existing independently granted erasure |
| inqivo.crm | No | Yes | Pending CRM API and privacy-only access slice |
| inqivo.advanced-workflows | No | Yes | Pending workflow designer, diagnostics and worker slice |
| inqivo.webhooks | No | Yes | Pending workflow designer and worker slice |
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

## Remaining enforcement before release

- CRM: deny ordinary list/detail, metadata and mutation access when the key is unavailable. Preserve authorized privacy-specific access and erasure without exposing ordinary CRM browsing. No personal data deletion upon downgrade.
- Workflows: free native email only, paid workflow details and diagnostics hidden, publishing cannot add paid actions without entitlement; check current capability before claiming a paid action. Waiting work must not consume attempts. Preserve order and ambiguous external-dispatch safeguards. Recheck downstream policy and entitlement before side effects.
- UI: reflect server decisions with clear Free/Pro messaging; never depend on UI hiding for data access. Recheck renewed entitlements and prove historical data is visible again.
- Ecosystem checkout: current shared billing type supports PerpetualPurchase, but subscription checkout is not proof of one-time payment fulfillment. Separate reviewed purchase, assignment, refund/revocation and perpetual licence issuance tests are required. No new payment provider or commercial settings in this slice.
- Validation: unit tests cover known/unknown host, local development without Hub, plan expiry, missing/null/empty capabilities, other products, unavailable Hub, catalogue parity and Analytics denial/no-stage-query/renewal. Complete browser and real host verification for Production-like Free, active, expired and renewed plans before V1 packaging. No release or publication authorization.
