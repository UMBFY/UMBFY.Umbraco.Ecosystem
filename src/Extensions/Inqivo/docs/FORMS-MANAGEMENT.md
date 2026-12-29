# INQ-03A — Forms management and list

Owner decision INQ-OD-04 (bounded approval, 2026-12-29): versioned, authenticated Umbraco backoffice API for authorized site-root selection, list/create/read/save/publish/archive and immutable version history; bounded pagination and input, stable GUIDs, revision conflicts and safe validation errors. Reuse the native section/root permission rules. No new grants, public submission endpoint, restore/delete or schema changes.

## HTTP contract

All paths are relative to `/umbraco/management/api/v1/umbfy/inqivo/forms`. Use the native Umbraco backoffice bearer session, no-store responses, JSON and camelCase names. The root GUID is only a selector; every operation re-resolves the authenticated actor and root via the existing scope. The site selector returns only roots the actor may manage; count and pagination are applied after authorization. It includes live top-level content roots whether currently published or not, consistent with INQ-02. No permission grants or administrator bypass.

| Verb | Path | Request | Success |
| --- | --- | --- | --- |
| GET | /sites | page, pageSize | 200 Page of { key, name } |
| GET | /{siteRootKey} | page, pageSize | 200 Page of form summaries |
| POST | /{siteRootKey} | { displayName, templateKey } | 201 draft |
| GET | /{siteRootKey}/{formId} | — | 200 draft |
| PUT | /{siteRootKey}/{formId} | { expectedRevision, displayName, definition } | 200 draft |
| POST | /{siteRootKey}/{formId}/publish | { expectedRevision } | 200 draft with updated pointer |
| POST | /{siteRootKey}/{formId}/archive | { expectedRevision } | 200 archived draft |
| GET | /{siteRootKey}/{formId}/versions | page, pageSize | 200 Page of version summaries |
| GET | /{siteRootKey}/{formId}/versions/{number} | — | 200 immutable version |

Pagination is one-based, default page 1 and pageSize 25, maximum page 100000 and size 100. Pages return `{ total, items }`. Version list for an absent form in the selected accessible root returns an empty page, indistinguishable from a form with no history; single-form/version reads return 404 if absent in that root. A requested unauthorized root returns 403. Version history snapshots do not expose actor IDs or raw persistence JSON.

Summary fields: id, siteRootKey, displayName, revision, publishedVersionNumber (nullable), createdUtc, updatedUtc, archivedUtc (nullable). Draft: summary and definition. Version: summary (id, number, displayName, publishedUtc) and definition. UTC timestamps are server-generated. Definition: submitLabel, successMessage, fields; each field has id, kind (canonical camelCase string), label, required, helpText and options [{ id, label }]. Stable field/option IDs are not derived from labels. Templates are blank, contact and lead-inquiry. Create returns a draft, not a publication; save never publishes.

Input: create body limit 8 KiB, save 512 KiB, revision-only actions 1 KiB; persisted definition remains limited to 256 KiB and all INQ-02 domain bounds. Expected revision must be positive and less than int.MaxValue; writes use the original atomic concurrency guard. Malformed requests are rejected by HTTP model binding; application failures use `{ code, issues: [{ path, code }] }` without raw stored JSON, exception text or input values. 400 invalid input, 401 no authenticated session, 403 denied scope, 404 scoped missing item, 409 revisionConflict / archived / storedDefinitionUnavailable. Oversized bodies are rejected by the host.

## Native UI slice

Forms is a section view in the Inqivo package inside the UMBFY shell. Select an authorized site; read a paginated list of form names, lifecycle states, published version and modification date. Create blank/contact/lead-inquiry drafts explicitly. Loading, empty, no-site-access, request error and busy states are handled. Native controls and Umbraco theme tokens support keyboard access; changing sites resets list and creation state, and canceled requests cannot update a new selection.

The list shows whether a published version exists, not whether the current draft equals that publication. INQ-03B adds a full-width Form Studio inside the Forms view. Overview, Forms and Studio occupy the available native backoffice content area; only the preview's readable form column is intentionally bounded. Open a form by name, add any supported field from the palette by click or drag, reorder by drag or explicit accessible move controls, and edit labels, help, required, options and form settings. Stable IDs survive renaming and reordering. The preview is inert and does not send requests, collect visitor input, or represent a public renderer.

Save explicitly persists a draft using its original revision; publish explicitly confirms a saved definition and creates a new immutable version. Client validation is advisory; the API remains authoritative. A conflict or ambiguous write requires a reload and does not silently overwrite local edits. A denied session clears the definition. Archived definitions are readable but cannot be changed. Unsaved edits prompt on Back, Reload, same-origin navigation links, beforeunload and cancelable browser traversal where supported; a non-cancelable SPA transition cannot be guaranteed to prompt. The editor is opened within the Forms view, not an independent deep link. No submission count or live visitor form is fabricated; INQ-04 supplies those.

INQ-03C adds an explicit **Archive** action to a clean saved draft (the expected revision is sent, never an implicit save or publish). The inline confirmation explains that archiving is irreversible in V1. Cancel makes no request. An active archived draft remains read-only, cannot be published, and can be reopened from the list. Concurrent changes and ambiguous writes require an explicit reload; no silent retry or overwrite.

The **Versions** view reads the existing scoped history API, ten summaries per page, and loads a selected immutable snapshot by version number. It displays the original publication name, timestamp, field labels/options, and design preview; it never loads the snapshot into the editable draft. The current-at-draft-load marker is based on the last successfully loaded draft pointer; refresh/reload to see concurrent publications. History is available on archived forms. Version requests are canceled on leaving the view or reloading; late responses cannot replace another selection. A denied version read clears both draft and history. No restore, duplicate, delete or new search/filter contract is introduced. Archive and publishing are unavailable in the Versions view; return to Builder or Preview for form-level actions. The existing full-width shell is retained and history stacks into a single column at narrow content widths.

## Validation

Mapper and client tests, and the existing dual-channel and dual-provider host tests run in CI. The disposable browser host seeds a second unpublished root and restricts synthetic editor fixtures to the first root, never changing production permissions. Browser tests cover anonymous/denied access, foreign root/descendant rejection, valid native draft creation, invalid input, stale revisions, immutable snapshots and archive. Real UI screenshot evidence is captured by the existing workflow; INQ-03B additionally asserts desktop view width, field editing/reorder, inert preview, save/publish, immutable history, conflict recovery and archived read-only behavior. INQ-03C further verifies history paging, snapshot differences, unsaved edit preservation, responsive stacking, canceled and stale archive requests, archived history, and a simulated revoked client read. This is a project-reference host, not a clean NuGet installation; package release validation remains INQ-09.

### Evidence

[Real desktop captures on Umbraco 17 and 18](evidence/inq-03a/README.md), with checksums and passing run references.

[INQ-03B full-width Overview, Forms and Form Studio evidence (U17/U18)](evidence/inq-03b/README.md).

[INQ-03C archive confirmation, immutable history and responsive layout evidence (U17/U18)](evidence/inq-03c/README.md).
