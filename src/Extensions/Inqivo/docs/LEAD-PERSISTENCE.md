# INQ-07A — scoped lead persistence

Owner approval: INQ-07A, extending INQ-OD-02 (issue #309). This is an internal, inactive foundation on the existing Umbraco 17/18 package. No public or management API, permission changes, new UI, scheduling, external delivery, operator retry, data extraction, automated contact matching/merging or retention.

## Additive migration

The package migration advances from `inqivo-workflow-persistence-v1` to `inqivo-lead-persistence-v1`. Existing tables, rows, immutable publications and workflow records are unchanged. Clean install and replay create only missing tables; an upgrade creates four empty tables.

| Table | Scope and stored data |
| --- | --- |
| `umbfyInqivoContact` | GUID identity, site root, independently entered bounded display name, optional email/phone and timestamps. No global or unique email/phone index; duplicate identities may coexist until an explicit reviewed merge policy is approved. |
| `umbfyInqivoLead` | GUID identity, site root, optional foreign key to a contact in the same site, bounded display name, status, revision and timestamps. A lead may exist without a contact. |
| `umbfyInqivoLeadSubmission` | GUID identity, site root, foreign keys to lead and accepted submission. Identity-only; unique submission ID means one submission may be linked to at most one lead, and one lead may link multiple submissions. No response values or other copied data. |
| `umbfyInqivoLeadActivity` | GUID identity, site root, lead foreign key, actor key, event kind, revision, previous/current status and timestamp. Unique lead/revision; creation and explicit status transitions only. No titles, names, emails, phones, free text, submission IDs, data snapshots or stored payloads. |

The stable status values are New (0), Contacted (1), Qualified (2), Won (3), Lost (4). New is the initial state. All explicit transitions are supported; no implicit rule, assignment or automatic status change. Status changes use expected revision and append activity in the same transaction; a matching same-status request is a no-op, and stale revision conflicts. The activity is an operational timeline, not an erasure audit trail.

## Site and transaction boundaries

The internal store requires a nonempty server-resolved site root and actor. It is not an authorization service; future callers must resolve their operation-specific grants and native root scope before calling it. No public caller is registered. Contact/lead lookup and creation use the requested root; corrupt cross-root contact references do not resolve. Linking validates the exact submission, form, immutable publication and scoped lead under the same form-row write fence used by submission acceptance and erasure. Repeating a valid link is idempotent; an existing link to a different lead conflicts. Database foreign keys and the unique index reject orphan/duplicate relationships.

Individual submission erasure retains the independent deletion grant and existing audit/replay contract. Under the same transaction it removes the identity-only association before deleting the verified submission. This serializes against linking and rolls back the association deletion if any erasure step fails. No link-specific activity or copied values remain. Independently entered contact/lead records and their status-only activity are independent data, not erased by deleting one submission. Dedicated contact/lead privacy operations and their permission policy must be approved before exposing the module; this is not an automatic erasure or retention policy.

## Validation and next gates

Host tests cover fresh schema, upgrade/replay, site isolation, duplicate contact independence, bounded status revisions, metadata activity, association uniqueness/FKs, rollback of lead and erasure transactions and concurrent link/erasure. CI uses the existing Umbraco 17/18 and SQLite/SQL Server matrix. The create-lead workflow descriptor remains metadata-only; no production invocation. Assignment, follow-up, notes, reviewed merging, privacy operations, independent lead permissions and native sidebar/management screens require subsequent approval.


INQ-07B activates the separately owner-approved [management contract](LEAD-MANAGEMENT.md) with independent permissions and confirmed manual privacy operations. The internal schema stays unchanged; automated matching, merging, delivery and retention remain disabled.


INQ-08E adds source-owned generated contacts/leads tracked separately from independent CRM records. See the [approved automation and erasure contract](WORKFLOW-LEADS.md).
