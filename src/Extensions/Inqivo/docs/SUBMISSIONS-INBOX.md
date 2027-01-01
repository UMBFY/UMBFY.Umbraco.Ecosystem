# INQ-04C.1 — Read-only submissions inbox

**Owner decision (30 December 2026, INQ-OD-02/04 continuation, issue #306):** the owner approved starting the proposed scoped inbox and privacy policy. Backoffice read requires an explicit configured user-group GUID allowlist as well as native Inqivo section and whole-site-root Browse access. For non-administrators, no automatic grant. The owner’s 1 January 2027 [administrator-access decision](V1-ARCHITECTURE.md) supersedes the original requirement for admin operation allowlists; native section and root authorization still apply. Export is a separate follow-up (04C.2) with independent permission, bounded rows and formula-safe CSV; no export endpoint, status mutation, deletion, retention, new data table or licence change in this slice.

## Configure read access

Set the following host configuration with the actual GUID keys of existing Umbraco user groups that should be able to read submission details. Section permission and effective native site-root access must also be granted to those users independently. The package never creates/grants a group. Empty, absent or malformed configuration fails closed for non-administrators. Native Administrators inherit the read grant without configuration, but still require native section and site-root authorization. Membership and site authorization are evaluated on each operation.

```json
{
  "UMBFY": {
    "Inqivo": {
      "Submissions": {
        "ReadGroupKeys": ["00000000-0000-4000-8000-000000000001"]
      }
    }
  }
}
```

The GUID above is an example only; replace it with the actual group key, not the group alias. Environment override: `UMBFY__Inqivo__Submissions__ReadGroupKeys__0`. Manage group membership in Umbraco and host configuration through the site's normal access-control process. Section navigation is not the permission boundary; users without read access see the denied state. A user with Forms access can still design forms without reading submission data.

## API and screen

Authenticated Umbraco management routes, all GET, under `/umbraco/management/api/v1/umbfy/inqivo/submissions`:

- `/sites?page=1&pageSize=25`: authorized roots only, names/keys/count scoped.
- `/{root}?page=1&pageSize=25&formId=<guid>&from=2026-12-01&before=2027-01-01`: form and UTC-day filters optional; start inclusive, end exclusive; page size 1–100, page 1–100000. Stable sorting by acceptedUtc descending and ID descending; not a snapshot across concurrent new arrivals. No visitor values, idempotency keys, consent detail, or raw JSON in list or count; no PII search.
- `/{root}/{submissionId}`: read-only response values with immutable publication labels, selected option labels, original form name/version, and exact recorded consent wording/grant. Optional empty fields shown as not provided; false consent means not granted, not affirmative withdrawal. Values are validated against the version's definition and exact canonical payload and consent evidence; unsupported/corrupt data is unavailable (409). A missing or foreign ID under an authorized root is 404. Denied root or group is 403; unauthenticated is 401. Archived forms retain readable historical submissions where scope remains authorized.
- All queries join submission, form and publication on their matching site/form/version identities; detail additionally scopes consent rows to the verified submission. No migration or schema change.

The full-width native Submissions view has site/form/date filters, pagination, a native right-hand modal sidebar (leaving the underlying table full width), an overview, submitted field values and original consent evidence, and persistent footer actions, and loading/empty/error/denied states. All field values are Lit text (no arbitrary HTML), never stored in browser persistent storage. The sidebar receives only root/submission selectors and an in-memory owner lifecycle signal; it loads/refreshes authorized detail itself. The client aborts stale requests and clears opened values on close, navigation, refresh, scope/filter/page change and access denial. A refresh denial closes the sidebar and purges the underlying list. Copy reference copies only the opaque submission GUID, never entered visitor values. Close, refresh, and reference copy are the only detail actions in this read-only milestone; CSV export, status and other mutations remain separate. API and client requests are no-store; administrators must avoid body/response logging or output caching for these routes and restrict access to appropriately authorized staff. This is not an erasure, retention, lead management, or audit-log implementation.

## Validation

Dual-channel unit/client tests, disposable U17/U18 × SQLite/SQL Server validation for archived/historical reads, deterministic paging and scoped filters, exact consent and corrupt evidence, plus real browser anonymous acceptance → authenticated metadata list → original detail; no duplicate record, date filter, native denied section, and allowed section without explicit inbox grant. Real browser tests capture full-width inbox, native sidebar, scrolled consent and narrow sidebar, filtered-empty and denied states; assert unchanged table width, persistent footer actions, reference-only clipboard, focus restoration after Close and keyboard Escape, and permission denial on opening or refreshing a detail. Only CI disposable group GUID is configured in the browser test script; no production/default access.

See [real browser evidence](evidence/inq-04c/README.md) for the exact source run and screenshot checksums.


INQ-04C.2 subsequently implements a separate list-level [CSV export contract](SUBMISSIONS-EXPORT.md); the sidebar remains read-only and does not export an individual submission.


INQ-04C.3 subsequently extends the sidebar with an independently authorized, individually confirmed manual erasure action and a scoped metadata-only history view. The original read-only contract remains the default for readers without deletion permission. See [manual erasure](SUBMISSIONS-ERASURE.md).


### Form-centric workspace (owner direction, 30 December 2026)

Records now live in the selected form’s Records tab; no separate inbox navigation or cross-form list is exposed in the UI. The existing API contract and permission checks are unchanged. The workspace route contains only the authorized site/form selectors. Date filters, pagination, sidebar detail, export and individual erasure remain available subject to their existing independent grants. Switching forms or leaving Records disposes stale list/detail requests and prepared CSV links. The site-wide deletion event history is clearly labeled as site-wide because the metadata-only audit intentionally does not retain original form or submission identifiers. The old Submissions route leads to Forms.
