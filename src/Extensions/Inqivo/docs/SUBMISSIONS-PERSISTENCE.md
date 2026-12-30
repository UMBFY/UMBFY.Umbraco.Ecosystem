# INQ-04A — Submission persistence and validation

**Owner decision INQ-OD-02 continuation, 30 December 2026:** approved the proposed submission/consent schema, normalized values against the exact published version, form-scoped idempotency and atomic acceptance rejecting archived, unpublished, foreign and stale forms. Continue with existing host NPoco/Umbraco migrations on SQLite and SQL Server. Store no raw body, IP address, user agent, credentials or PII in application logs. This decision does not approve a public route, visitor scope/anti-abuse contract, inbox/export permission grants, retention/deletion, workflows, new licences or external calls.

## Schema

Append `inqivo-submissions-v1` from `inqivo-forms-v1` in the existing package migration plan. The deployed Forms step and tables remain unchanged; create the new parent before the child and use table-existence guards. Existing curated records are retained. The package remains non-packable; the release version/stamp will be set in INQ-09.

| Table | Columns | Constraints/indexes |
| --- | --- | --- |
| `umbfyInqivoSubmission` | id, siteRootKey, formId, formVersionId, idempotencyKey, valuesSchemaVersion, valuesJson (unbounded DB text with bounded app input), acceptedUtc | GUID PK, no-cascade FKs to form and immutable version, unique (formId, idempotencyKey), site/acceptedUtc/id index |
| `umbfyInqivoConsent` | id, submissionId, fieldId, granted, label (200), helpText (1000) | GUID PK, no-cascade FK to submission, unique (submissionId, fieldId) |

Form and version membership and scope are validated in the acceptance store, rather than trusting separate FK references to prove that the version belongs to a particular form. Consent evidence inherits scope, version and UTC time via the submission. Each published consent field has a record of its original label and help text plus whether it was granted. Absent/false optional consent is **no grant**, not evidence of an affirmative opt-out. Required consent must be explicitly true. No additional metadata or analytics are collected.

## Internal input and normalization

INQ-04A introduced no public HTTP endpoint or public SDK. The separately approved INQ-04B native Razor transport is documented in [public forms](PUBLIC-FORMS.md). The internal store accepts a separate, server-resolved `SubmissionSite`, a form ID, publication ID, non-empty form-scoped idempotency GUID, and a list of field-ID/value-list pairs. The future public adapter must resolve the actual published page/site on the server, enforce visitor eligibility and bind the request to an authorized rendering context. It must never construct this trusted site directly from a posted GUID; INQ-04A by itself is not a public access gate.

- Maximum 100 fields, 100 values per input field, 5,000 chars per raw value, 128 KiB aggregate raw UTF-8 values and 128 KiB canonical serialized UTF-8 values. Reject null/invalid UTF-16, duplicate or empty field IDs, unknown fields, too many values, invalid cardinality, and invalid/unknown/duplicate option IDs. Publication definition remains validated and bounded by INQ-02.
- All eleven existing kinds supported. Trim outer text whitespace; short text up to 500 chars, long text up to 5,000 (CRLF/CR canonicalized to LF). Reject control characters except line breaks/tabs for long text. Email: syntactic single address only, up to 254, no display names or whitespace; no claim of delivery or mailbox existence. Telephone: up to 64 chars, ASCII digits and international formatting punctuation, optional single leading plus.
- Numbers: invariant decimal, up to 28 input digits, no separators/exponents, canonical decimal without extra trailing zeros. Date: valid ISO date `yyyy-MM-dd`. Single choice: one known option GUID. Multi-choice: selected option GUIDs in published option order. Checkbox and consent: exact true/false, absent becomes false, required must be true.
- Canonical JSON schema version 1 is an ordered array of `{fieldId, values}`, where values are normalized strings; optional empty scalar/choice fields omitted, booleans explicit. It follows publication field order, so reordered equivalent attempts have equal representation. Store no rejected input. Issue objects contain codes and field IDs only, never submitted text. Do not log values, consent evidence, requests or identifiers that could expose visitor data. Render all stored text safely encoded in future surfaces.
- No upload, rich HTML, custom script/regex, hidden inputs, arbitrary privileged values or field schema changes.

## Acceptance transaction

Before any DB read the store acquires a writer with a parameterized, site-scoped no-op conditional UPDATE on the exact active published form. On SQL Server the row lock is shared with Forms' publish/archive lifecycle (exclusive write-lock contention); on SQLite this starts the writer transaction before reading. The draft revision and update metadata are untouched. This makes publication/archival and acceptance mutually serialized on the owning row, including concurrent hosts using the same database.

1. Unavailable: no matching active published form in the trusted root. Read the publication via the matching form/root and its current publication pointer; malformed/unsupported definition or a damaged pointer fails closed. Reject non-current publication IDs.
2. Validate and normalize against the immutable publication, never the draft.
3. Under the same lock look up the form-scoped idempotency key. Same current version and canonical payload returns the original opaque receipt and UTC time with no new row; same key with different valid values or publication returns conflict. Stale/archived/unpublished forms do not accept even retries; a previous acceptance is not undone. No separate hash of visitor values is stored. The database unique index is a second concurrency guard.
4. Insert normalized submission and per-consent evidence together, then complete the scope before returning acceptance. Failure rolls back both; no workflow or network action occurs. Use this store as a top-level transaction at the future public handler so the receipt is returned only after the actual transaction commits. INQ-05 will add its durable enqueue within this same acceptance boundary before any workflow is enabled.

No UI, deletion, data export, licence change, retention cleanup, public registration or runtime processing of real visitor data in this slice. The schema and internal acceptance path are not an authorization boundary for arbitrary external calls.

## Verification

Existing CI foundation/unit tests for both Umbraco channels, dedicated real-host U17/U18 × SQLite/SQL Server matrix, and unchanged real backoffice browser journeys. New tests cover all field kinds, bounds, unknown/duplicate fields/options, required consent, canonical idempotency, immutable snapshots despite draft edits, site/version isolation and corrupted definitions, unique/FK constraints, upgrade from Forms-only schema and replay, two concurrent duplicate attempts, publish/archive races, forced consent insert failure and rollback/retry. New screens and screenshot evidence are planned for INQ-04B/C, not invented here.

Before a public endpoint is registered, INQ-04B requires approval of the precise rendering, trusted site/culture, anti-forgery/origin, rate/size/honeypot, idempotency and safe response contract. INQ-04C must separately approve operation-scoped inbox/detail/export permissions and privacy boundaries. No automatic destructive retention is authorized.


INQ-04C.3 subsequently adds the approved [manual erasure contract](SUBMISSIONS-ERASURE.md), including an additive metadata-only audit table and replay guard under the existing acceptance write fence. Automated retention remains disabled.


INQ-05A creates inactive [workflow persistence](WORKFLOW-PERSISTENCE.md) tables; acceptance does not create any workflow rows. Future activation must extend the same transaction, validate exact configuration scope and prevent duplicate or erased submissions from producing new work.
