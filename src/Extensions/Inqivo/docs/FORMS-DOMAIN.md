# INQ-02 — Forms definition and lifecycle engine

Refs #304. The domain, application and persistence layers are internal to Inqivo. They do not expose an HTTP API, a public SDK, a renderer, a submission service, a new section, an access grant or commercial rules. INQ-03 will supply the editor and its reviewed management contract. No DDL or package dependency changes.

## Owner decision — INQ-OD-02 Forms-specific continuation (29 December 2026)

The owner approved the recommended Forms scope and archive policy in the development conversation: a form belongs to a live top-level Umbraco content root; operation requires authenticated, active backoffice user with native Inqivo section access, effective content start-node scope covering the root, and native Browse authorization on that root. No explicit admin bypass, automatic grants or global form scope. The resolver uses Umbraco's effective start-node calculation (null/unrestricted and the system-root sentinel still require native Browse). Access to a descendant alone does not grant management of forms owned by its root. The request supplies a root only as a selector; actor identity comes from the current backoffice user. A deleted/trashed/moved-under-another-root document no longer qualifies. Every application call resolves authorization afresh and every database read, count, version lookup and mutation includes the verified root. Root membership and authorization are evaluated at the operation boundary; no permission decision is stored with a draft or trusted from client input.

Archive sets actor/time and advances the draft revision, blocks draft edits and new publication, preserves the publication pointer and every historical version for management inspection, and does not introduce delete, restore, automatic retention, submission, or public-read behavior. Public availability of archived forms will be enforced by the future public renderer/submission gate, not a public endpoint in this PR.

This approval is scoped to Forms operations. It does not approve the wider permissions/retention matrix, future stored schemas, public contracts or licence changes.

## Definition (internal schema version 1)

- `FormDefinition`: plain-text submit label, success message and ordered field list. Existing field IDs survive renaming/reordering; when changing the kind of a field on the current draft, assign a new ID. Versioned snapshots retain the exact original identifiers and labels.
- Fields: stable non-empty GUID, kind, required flag, label, help text and choice options (stable GUID + display label). Supported kinds: short/long text, email, telephone, number, date, checkbox, select, radio, multiple checkboxes and consent. Consent text is a customer-authored field label; the engine neither grants consent nor records evidence in this milestone.
- Drafts may be empty; publishing requires at least one valid field. Non-empty labels, distinct field IDs and per-field option IDs/labels, recognized kinds, choice-only options and bounded lengths/counts are validated; unsupported kinds or malformed stored documents fail closed. All text is plain data; the future renderer must HTML-encode it. No arbitrary HTML, custom regex, script, field upload, hidden privileged input, conditional logic, workflow or network call is introduced.
- The format is serialized as camelCase versioned JSON, string enum values, with bounded depth and 256 KiB UTF-8 document limit, 100 fields/100 options per field, labels 200 and help/success message 1,000 characters. Unknown stored schema versions or incompatible/corrupt definitions cannot be opened or overwritten by this implementation. No public shape is promised.
- Starter templates: blank, contact, lead inquiry. Each instantiation generates new identities; no templates or demo records are inserted at installation.

## Lifecycle

`FormService` resolves the current site/actor and delegates to `IFormStore` (internal). Store operations require a root/actor, and use parameterized NPoco queries. List/history are paged (maximum 100 per page); version reads join the parent and filter root. Invalid roots and unauthorized requests never call the store. Knowing a form/version ID alone is not access.

Create initializes revision 1 and no published version. A save atomically advances the expected revision and changes only the draft; it does not publish or change the site. Publish validates the persisted draft, conditionally advances the pointer/revision in a single transaction, checks the highest existing version after acquiring the row write fence and appends an immutable snapshot. A conflict produces no version; a damaged pointer rolls back. Draft changes do not modify published name, JSON, IDs or timestamps. SQLite starts write operations with a no-row-match write to obtain its writer lock before any reads; SQL Server's revision-scoped conditional update provides the fence. The database unique (form, version) key remains a second guard. Archive also uses the same revision/scope/active guards. There is no operation to edit a published row, transfer a form to another root, delete, or restore.

## Verification

Unit tests cover definitions, validation, stable IDs and version codec. The existing four-job U17/U18 × SQLite/SQL Server matrix uses the actual Forms store and disposable Umbraco host to test creation, edits, archive, version history, transaction rollback, cross-site access, concurrent publishers and actual native site authorization with synthetic non-admin users and groups. The application tests revoke access after use to verify no cached authorization. No external account, Starter Kit, submitting data, or production test fixtures are needed. No screen created or changed in INQ-02; [INQ-01C screenshots](evidence/inq-01c/README.md) still apply, and the browser workflow verifies the existing Overview.

INQ-03 requires the separately reviewed management API contract and accessible backoffice Builder workflow (with screenshots). Later gates add public rendering, value validation/consent and reliable submissions.
