# INQ-08F — Signed metadata-only webhooks

Owner-approved 1 January 2027, targeting `feature/inqivo`. Reuse the existing site-scoped workflow action and lease/dispatch ledger. Delivery is disabled by default. No migration, access grant, package dependency, licensing, operator retry or automatic retention changes.

## Host opt-in

The existing processor must be enabled and the site root explicitly allowlisted. Configure one destination per root through trusted host configuration; never configure endpoints or secrets in an Umbraco workflow. The following deliberately disabled example uses placeholders; supply the actual root UUID, public HTTPS endpoint and a secret from the host secret store. Generate a random 32–64-byte signing key and store it as Base64. Do not commit real keys or URLs containing secrets.

```json
{
  "UMBFY": {
    "Inqivo": {
      "WorkflowProcessor": {
        "Enabled": false,
        "SiteRootKeys": ["00000000-0000-0000-0000-000000000001"]
      },
      "WorkflowWebhook": {
        "Sites": {
          "00000000-0000-0000-0000-000000000001": {
            "Enabled": false,
            "Endpoint": "https://hooks.example.com/events",
            "SigningKey": "<secret from host configuration>"
          }
        }
      }
    }
  }
}
```

Missing, malformed or disabled configuration fails closed. The live top-level root must be verified again before reservation. The workflow designer shows whether syntactically valid host configuration and worker allowlisting are present, not whether the remote host is healthy. Editors configure the existing webhook action without mappings or payload customization; the endpoint and key are never returned by the management API. The endpoint is resolved at dispatch time. All processing nodes must run the same upgraded package and configuration before enabling this action. An unavailable action remains queued; later opt-in may process existing queued work for that site, so review the backlog first.

## Delivery and receiver contract

POST JSON with exactly four fields: `eventType` (`inqivo.form.submitted`), `deliveryId` (stable action checkpoint UUID), `formId`, and `formVersionId`. No submission ID, user or contact identifier, values, consent, labels, names, visitor metadata, IP or user-agent. Do not include secrets or personal information in the configured URL. Request headers: `X-Inqivo-Delivery` (same UUID), `X-Inqivo-Timestamp` (UTC Unix seconds), `X-Inqivo-Signature` (`sha256=` followed by lowercase hexadecimal HMAC-SHA256 of ASCII timestamp, a literal period, then the exact UTF-8 JSON bytes using the decoded key). The receiving service should verify the HMAC in constant time, reject stale timestamps, verify the delivery ID and deduplicate accepted deliveries before acting. A 2xx is acknowledgement, not proof of downstream processing.

Only public DNS hostnames on HTTPS port 443 are supported. Reject credentials, query, fragments, non-DNS or local hostnames. Resolve at connect time, accept only public IPv4 A records and reject mixed public/private IPv4 answers; pin one validated address to the TCP connection without re-resolution. IPv6-only endpoints are unsupported in V1. TLS validates the original DNS hostname and certificate normally. No redirects, proxy, ambient credentials, cookies, tracing-header propagation, connection reuse or fallback connection. Ten-second request timeout, five-second connection timeout, bounded response headers; do not read or persist response bodies or HTTP status. Host operators must also enforce network egress restrictions against internal infrastructure and ensure third-party telemetry does not capture URLs, headers or payloads. Public-address checks cannot establish the safety of an operator's network routing or the remote service.

## Reservation and privacy

Validate the immutable form, workflow, source receipt and canonical fields under the existing form fence; persist a running dispatch marker before leaving the DB scope. No HTTP or DNS inside the transaction or public request. Only a verified lease can record success and advance. Any non-2xx, error, timeout, cancellation or expired abandoned reservation becomes terminal outcome unknown; never repeat an ambiguous send automatically. Once a reservation exists, a crash before actual send can also produce unknown, intentionally preferring no duplicates over guaranteed delivery. A terminal delivery stops subsequent workflow steps. Existing source submission erasure deletes the workflow records; if erasure wins before reservation, prevent the send. After reservation, an in-flight notification cannot be recalled, and late completion cannot recreate erased records. Remote processing and retention belong to the receiving service. Diagnostic API/UI exposes fixed states/codes only; no raw errors, destination, request/response or key.

## Verification

Policy and HMAC unit tests use synthetic configuration and public/private address literals without DNS or live HTTP. Real host tests use a fake transport and verify opt-in, live-root and lease checks, committed reservation, duplicate prevention, uncertain outcomes and erasure. Browser coverage confirms the disabled status and action configuration without bindings. Validate both supported Umbraco channels and database providers through existing impact CI.
