# ContentStudio M3: backoffice UX (proposed)

> **Status: M3.6 Implemented (0.3.8)** for AI Studio workspace, preflight, job progress, proposal review, **Apply to
> draft** confirmation, unsaved-workspace guard, workspace reload after apply, and conflict-aware revert UI. OD-11
> still **Proposed** (rule-level impact only). This refines [BACKOFFICE-UX.md](BACKOFFICE-UX.md) (screens C and D) for
> the M3 scope and does not replace it. Part of the [M3 architecture](M3-ARCHITECTURE.md).

## 1. Principles

1. **Native first.** Lit and Umbraco UI Library (UUI) components, Umbraco's extension types (workspace views, workspace
   actions, modals, menus, entity actions, conditions), Umbraco's localization and context APIs. No bundled UI
   framework, no iframe, no custom design system, no replacement of the Content or Media sections.
2. **Prefer workspace views and modals to new top-level surfaces.** Editors work in the document workspace; the
   feature should appear there, as the existing "Health & SEO" workspace view does today. Administrator configuration
   lives in the **Settings** section, where Umbraco's own section permission is already the right boundary.
3. **No fake controls.** Every visible control does something real now. A feature that is not available is either
   absent or shown as an explicit, reasoned, non-interactive state ("Needs a provider: ask an administrator"), never
   as a button that does nothing, a disabled control without an explanation, or a placeholder number.
4. **The UI is not the security boundary.** It reflects server decisions; it never enforces them. Every action is
   re-authorised on the server.
5. **Honesty about uncertainty.** Cost and token figures are labelled estimates. Scores are advisory and provisional
   until the owner approves the policy. Nothing claims a ranking or compliance outcome.

## 2. Surfaces and extension points

| Surface | Umbraco mechanism (proposed) | Audience |
| --- | --- | --- |
| **Create & Improve** | A **document workspace view** ("Content Studio") that extends the existing Health & SEO view, plus a **modal** for the brief and pre-flight | Authors |
| **Proposal review** | A **workspace view** for a proposal, reached from the document view, the history list or the review queue; **modal** only for confirmations | Reviewers |
| **History** | A tab in the document workspace view (per document) and a list in the Content Studio dashboard (site-wide, permission-filtered) | Authors, reviewers, administrators |
| **Settings** | A **Settings-section menu item with a workspace** ("Content Studio") with views: Providers, Mappings, Brand voice, Limits, Transmission, Permissions summary | Administrators |
| **Entry from native UI** | An **entity action** on documents ("Improve with Content Studio") that opens the workspace view (it does not perform the action itself) | Authors |

The existing Content-section dashboard (Overview, All content, Health & SEO, Schema) stays; M3 adds an "Open proposals"
and "Jobs" summary where real data exists.

Permission conditions hide surfaces a user cannot use, but **hiding is not authorisation**; an API call without the
policy returns 403 regardless.

## 3. Create & Improve

### 3.1 Intent

- **Improve** (primary): propose better values for mapped text/SEO fields of an existing document, optionally using
  existing values as context.
- **Create** (M3 meaning): propose values for **empty** mapped fields of a document the author has already created in
  Umbraco's own Create flow. M3 does **not** create new documents (OD-10). The UI says so rather than offering a
  "Create page" button that would imply it.

### 3.2 Flow

1. **Entry.** From the document workspace view or the entity action. The header shows site root, culture, and the
   draft/published basis, as in BACKOFFICE-UX.
2. **Readiness panel** (only if something is unmet). A short list of unmet conditions with who can fix each:
   no provider configured, transmission consent missing, key ring unavailable, licence capability absent, mapping
   needs review. Generation is not offered until clear. M2 health and manual remediation remain fully usable.
3. **Select fields.** The list of **mapped, supported** roles for this document type, with each field's current value
   (truncated), constraint (max length, mandatory), and mapping confidence. Fields with no explicit mapping are shown
   as "Not mapped" with a link (for administrators) to Settings → Mappings; they cannot be selected. Unsupported
   editors are listed with the reason and are never selectable.
4. **Brief.** A text area with a visible character count, an explanatory note that the brief and selected content are
   sent to the named provider, and optional tone/length hints that map to real prompt parameters (no decorative
   sliders).
5. **Pre-flight modal** (UUI modal): destination host, data categories, item count, estimated tokens and cost (labelled
   "estimate"), cap status, and the statement "Generates a proposal. Nothing is saved to the page." Primary action
   "Generate proposal". Large runs require an extra confirmation bound to the estimate.
6. **Progress.** Job status with an `aria-live` region and plain-language states (Queued, Running, Completed,
   Failed, Cancelled). **Cancel** is real and always shown while cancellable. No percentage unless the backend
   reports one (it does not for a single provider call; use indeterminate UUI progress).
   Polling with backoff against the job resource; a browser reload resumes by job id.
7. **Result.** On `Completed`, navigate to the proposal review. On `Failed`, show the normalised kind, the scrubbed
   provider message (to permitted users), what was tried (attempts), and the actions that make sense (retry, edit
   brief, contact an administrator for credential issues). Validation failures state that **no proposal was created**.

## 4. Proposal review

The review screen satisfies BACKOFFICE-UX screen C and the M3 jobs/proposals design.

- **Header:** document, culture, provider and model id, created by and when, proposal state, snapshot facts (content
  version, "generated from draft/published"), and an expiry notice reflecting retention.
- **Rows** (one per item): field name and alias, **before / after** diff, constraint and live character count against
  the max length, rationale, source labels (which context fed it), and the decision control.
  - Text diff for plain text; for rich text, a **sanitised rendered** comparison with a source toggle. Proposed markup
    is rendered only after server-side sanitisation; the client never injects unsanitised HTML.
  - Decision control: **Accept** / **Reject** as a labelled radio group, not colour alone. Unsupported items have no
    accept control and state why.
  - **Edit** (if approved by the owner, OD-10): an inline editor that revalidates against the same constraints on the
    server and marks the item "edited by reviewer".
- **Rule-level impact, not a score delta.** Because the scoring policy is provisional (OD-11), the review shows which
  health **rules** would change status for the accepted items (for example "SEO description: now present, length in
  advisory range"), not a number. A numeric score change appears only after the owner approves the policy.
- **Final confirmation (modal):** page, culture, version, the count of accepted items, and the sentence **"Saves a
  draft only. This does not publish."** Primary action "Save as draft".
- **Blocking conditions** shown precisely, each with its remedy:
  - content or schema or mapping changed → proposal is `Stale`; offer **Regenerate** (new proposal) or, where
    permitted by the rebase rule, **Re-validate**;
  - unsaved changes in the open document → "Save or discard your changes first" (apply is refused);
  - lost permission → "You no longer have permission to update this page";
  - concurrent decision by another reviewer → shown with their decision.
- **After apply:** a success state with the new draft version, a **Revert** action (if permitted), a link to the native
  editor, and a note that publishing is a separate native action. The open document workspace reloads so the editor
  sees the applied draft.
- **Discard:** reject all, with no page modification.

## 5. Settings

Reached from the Settings section. Each view appears only if the user holds the relevant permission. Read-only
summaries are available to those with view-only access.

### 5.1 Providers

- List of provider connections: kind, display name, endpoint host, model id, **credential state** (Configured /
  Unreadable / Not configured, updated by and when), last health result, consent state.
- Add / edit connection. **Credential field is write-only**: no prefill, no reveal, no copy. "Replace key" validates
  with a health check before saving; "Delete key" confirms its consequences (queued jobs fail).
- **Key-ring status** banner: durable and shared (OK) / unreadable / unattested, in plain language with a link to the
  runbook. When unmet, credential entry is **not offered** and the reason is shown.
- "Test connection" runs the health check (no content sent) and shows the normalised result.
- Endpoint host shown with the **deployment allowlist** result ("Allowed by deployment configuration" or "Not allowed;
  an operator must add it"). The allowlist itself is **not editable here** by design.

### 5.2 Mappings

- Per site, per document type (and element type, composition): each role with its effective property, **confidence**
  (explicit / suggested / unmapped), status (Valid / Needs review / Broken / Ambiguous), and last changed by.
- Editing: choose a property from those that actually exist on the type and are plausible for the role; a role can be
  set to "Intentionally none". **Promote suggestion** is a distinct action showing the heuristic's reason.
- A drift list for `NeedsReview` / `Broken` entries, with **Re-confirm**.
- Export / import with a preview step (see the mapping doc).
- Guidance fields (purpose, role guidance, tighter max length) where applicable.

### 5.3 Brand voice

- A site-level text block (and optional per-culture variants) used in prompts. Shows its length, the statement that it
  is sent to the provider, version history (who/when), and a **preview of exactly what portion of a prompt it
  contributes** (without the page content).
- No "AI personality" gimmicks; it is instructions text.

### 5.4 Limits

- Per job, per user/day, per site/day caps within deployment maxima; confirmation threshold; optional **customer-entered**
  price per token table. Current usage this period read from the ledger. Where prices are not entered, cost is shown as
  "Not estimated", not zero.

### 5.5 Transmission

- Data categories allowed, exclusion rules (document types / subtrees never sent), the consent acknowledgement with who
  and when and the policy text version, and revoke.
- The consent text itself is owner/legal-approved copy (OD-05), not placeholder prose.

### 5.6 Permissions (summary, not a second permission system)

- If permissions are expressed through Umbraco's user group permissions (OD-08), the real editing surface is
  **Umbraco's own user group editor**. This view is a **read-only effective summary** (which groups hold which Content
  Studio permissions) with a link to the user group editor. Duplicating a permission matrix here would be a fake
  control: editing it would not match what the server enforces.

## 6. History

- **Per document:** timeline of jobs, proposals, decisions, applies and reverts with actor, time, provider/model,
  outcome, estimated usage, and links to the proposal. Filter by outcome and actor.
- **Site-wide:** paged list scoped to what the user is permitted to see (no leakage of restricted subtrees), with
  filters (document type, state, actor, date, provider).
- **Detail:** audit entries, apply record (fields changed, versions), revert availability and conflicts.
- Entries show retention: "Stored values removed on <date>" once purged; hashes and metadata remain per policy.
- **Revert** is available from an applied entry to users with permission; conflicts are listed per field with a link
  to the native editor.

## 7. States every list and screen must handle

Loading, empty (with a reason and a next step), error (with correlation id), stale cache, permission denied,
unsupported property, provider unavailable, partial failure (some items valid, some not: whole result rejected, as
designed), and "feature not enabled".

## 8. Accessibility, localization, responsiveness

- Keyboard-only operation of every flow; visible labels; focus moves into modals and returns on close; focus is
  placed on the heading after navigation to review.
- `aria-live` announcements for job state changes and apply results; progress is not conveyed by colour alone.
- Diff and decisions are available as text, not only colour; Accept/Reject are labelled.
- Contrast and reduced-motion respect Umbraco theme tokens; no custom colour palette.
- Strings are localised through Umbraco localization with English first; no concatenated sentence fragments.
- Small screens: the three-zone layout stacks; the review rows remain operable; the final confirmation is reachable
  without horizontal scrolling.

## 9. Client technical notes (proposed)

- Lit/TypeScript/Vite, the package's existing `Client/` project and build; generated OpenAPI client from the
  management API definition, as for existing endpoints.
- State via Umbraco context APIs and controllers; no global singletons holding secrets.
- The secret field's value is cleared from component state immediately after submission; the generated client model
  for **reading** a provider has no secret property.
- The client never calls a provider and has no provider endpoint or credential knowledge.
- Dual-channel: extension manifests and APIs used must exist on Umbraco 17 and 18; any difference is isolated and
  covered in the 17 compatibility project.
- Tests: component tests for the states above, accessibility checks, and browser checks against a real host for the
  review and apply flow.

## 10. Explicitly not in scope

Implementing any component; a "Publish" or "Publish all" control (there is none, in any phase of this plan); a bulk
review wizard (M7); Block Grid visual review (M4); media and image review (M5); an insights panel (M6); a
credential reveal or copy feature; a prompt editor exposing proprietary templates.
