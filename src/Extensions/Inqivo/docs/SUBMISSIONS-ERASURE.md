# INQ-04C.3 — Secure manual submission erasure

**Owner decision, 30 December 2026 (INQ-OD-02/04 continuation, issue #306):** manual, individually confirmed deletion is approved. Independent deletion permission, atomic erasure of submitted values and consent evidence, and metadata-only audit history are required. Automated retention remains disabled.

## Authorization and operations

The current authenticated backoffice actor must have the submissions read and independent deletion grants, native Inqivo section and whole-site-root Browse authorization. Non-administrators need both configured groups; export does not imply erasure. Native Administrators inherit both operation grants per the [1 January 2027 owner decision](V1-ARCHITECTURE.md), while the same native scope and explicit confirmation are required. Configure group GUIDs in addition to the existing read/export settings:

```json
{
  "UMBFY": {
    "Inqivo": {
      "Submissions": {
        "DeleteGroupKeys": ["<deletion-group-guid>"]
      }
    }
  }
}
```

An absent or empty allowlist denies deletion and history for non-administrators. Authorized readers can check GET `{root}/delete-access`. The authenticated, no-store management API accepts POST `{root}/{submissionId}/erase` with JSON `{"formId":"<guid>","confirmed":true}`. The server checks scope and permission, validates confirmation and matches the actual submission, form and published version; archived forms are supported. Success returns 204, malformed/ unconfirmed requests 400, unauthorized site or operation 403, unknown or mismatched target 404, and inconsistent erasure state 409. There is no public, bulk or scheduled deletion route. A native destructive confirmation in the detail sidebar explicitly warns that deletion cannot be undone. Site-scoped, paginated GET `{root}/deletion-history` requires the same deletion access; only event ID, actor key and UTC deletion time are returned.

## Transaction and replay protection

A new additive, provider-compatible migration creates `umbfyInqivoSubmissionErasure`. The transaction takes the existing form-row write fence shared with acceptance, validates the target, erases consent rows and the submission row (including values and original idempotency key), and inserts the audit record. All changes commit together or roll back. Concurrent deletion attempts cannot create duplicate events; an old accepted public request cannot recreate an erased submission. Forms, draft/published form versions and other submissions are not modified by erasure.

The audit table contains an independent event ID, site root key, authenticated actor key, UTC time and a unique one-way SHA-256 fingerprint of the site/form/high-entropy random idempotency key. The fingerprint is an internal replay guard, not a hash of submitted values, and is never returned by history. No raw request key, submission identifier, submitted values, visitor metadata or consent evidence remain in the audit row. Audit metadata persists; there is no automatic retention job or retrospective deletion policy. Do not enable request/response body logging or caching for these routes.

## Boundaries

The active detail sidebar is closed and the inbox refreshed after successful erasure; prepared CSV links in that view are revoked before opening detail. This cannot retract previously downloaded files, independent sessions, external copies or historic backups. Operators must handle those separately; this is not a claim of regulatory compliance. Future lead relationships, workflows, queued or external processing must integrate the erasure contract before being enabled. No licence or package dependency changes are introduced.

Provider regression tests cover migration from the existing schema, consent and submission erasure, failure rollback, scoped history, archived forms and replay/concurrent deletion. Client and disposable real-host tests cover distinct read/export/delete roles, authorization denial, confirmation cancellation, successful erasure, refreshed lists and metadata-only history.


The owner subsequently requested records within each form. Erasure, export and audit remain governed by the same server contracts; the Records tab is fixed to the selected form and site. Site deletion history remains site-wide rather than acquiring an identifier that would weaken the approved metadata-only contract.


INQ-05A adds the inactive [workflow persistence](WORKFLOW-PERSISTENCE.md) schema. The erasure transaction removes the verified submission's queue/checkpoint/execution rows before deleting consent and submission, with the same authorization, writer fence, replay protection and audit record. It does not erase workflow version configuration or other submissions. There is no active delivery; in-flight coordination must be approved before enabling workers.


INQ-07A adds inactive [lead persistence](LEAD-PERSISTENCE.md). Erasure deletes the verified submission's identity-only lead association under the same form fence and audit transaction, including rollback on failure. No submission data or identifier is stored in lead activity. Independently entered contact and lead records remain independent; their separate privacy operations are gated before management activation. No deletion grant or retention policy changes.


INQ-08E extends the same transaction to erase workflow-generated source-owned CRM records, including notes, work and activity, without deleting independently entered contact or lead records. See the [approved automation and erasure contract](WORKFLOW-LEADS.md).
