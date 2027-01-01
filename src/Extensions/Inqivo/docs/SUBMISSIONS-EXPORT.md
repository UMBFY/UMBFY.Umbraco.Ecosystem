# INQ-04C.2 — Secure CSV export

**Owner-approved contract (30 December 2026, INQ-OD-02/04 continuation, issue #306).** Basic export remains a free feature; this slice introduces no licence, schema, retention, erasure, workflow or lead changes.

## Authorization and scope

An authenticated backoffice actor must satisfy the read and independent export grants, native Inqivo section access and whole-site-root Browse authorization. Non-administrators need both configured allowlists; empty, absent or malformed allowlists grant nothing. Native Administrators inherit both operation grants per the [1 January 2027 owner decision](V1-ARCHITECTURE.md), not native site access. Configure group GUIDs under the existing submissions settings:

```json
{
  "UMBFY": {
    "Inqivo": {
      "Submissions": {
        "ReadGroupKeys": ["<read-group-guid>"],
        "ExportGroupKeys": ["<export-group-guid>"]
      }
    }
  }
}
```

Use a single selected site and form, including archived forms, and the applied optional date filters (UTC inclusive From, exclusive Before). All matching submissions, not just the displayed page, are exported. The server revalidates actor and site authorization before delivering the complete file. No cross-site or all-form exports. GET root/export-access reports capability only to authorized readers; GET root/export?formId=...&from=...&before=... delivers a fixed attachment under the authenticated submissions management API. Both use no-store. The browser confirms the scope and personal-data warning, then prepares a short-lived, single-use native download link (60 seconds) so the browser can download through a real user gesture. The link is revoked on scope change, refresh, navigation, expiry or after download; no persistent data.

## Data format and limits

UTF-8 with BOM, quoted comma-delimited cells and CRLF record separators. One row per submitted field/value, including an empty value row for unanswered fields, and separate rows for individual choices. Columns include submission/form/version/field references, historical published form and field labels, accepted UTC timestamp, field kind, choice ordinal, value, consent granted and original consent text. All cells are quoted and potentially formula-like values are prefixed with an apostrophe (including leading whitespace, control/format characters and fullwidth operators); this deliberately changes the literal spreadsheet representation for safety. No raw stored JSON, idempotency keys, visitor metadata or secrets. 

The limit is 1,000 submissions and 10 MiB including headers and BOM. A zero-result export contains only headers. Invalid filters return 400, forbidden access 403, bound exceeded 413 and inconsistent or invalid historical data 409. No truncation or partial downloads. The UI prompts users to narrow filters rather than silently exporting a subset. Do not enable HTTP body logging, response caching or external transmission for these routes. Authorized recipients remain responsible for secure storage, sharing and disposal of extracted personal data.

## Validation

Unit tests cover CSV quoting, formula prefixes, versioned labels, multiselect, consent, limits, corrupt data and revocation. Provider tests cover scoped selection and historical evidence. The disposable real-host browser suite exercises a download, confirmation/cancellation, anonymous and foreign scope rejection, read-only and export-without-read denial, and date filtering on both supported Umbraco channels. Evidence uses synthetic data only.


INQ-04C.3 adds [manual erasure](SUBMISSIONS-ERASURE.md), not an export permission. Prepared links in the current inbox are revoked before opening the sidebar; erasure cannot retract copies previously downloaded or prepared in independent sessions.
