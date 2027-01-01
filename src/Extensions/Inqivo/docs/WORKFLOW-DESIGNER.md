# INQ-06A — form-specific workflow designer

Owner-approved 30 December 2026 (issue #308), targeting feature/inqivo. Later approved execution policies are documented separately: [email](WORKFLOW-EMAIL.md), [lead automation](WORKFLOW-LEADS.md), and [webhook](WORKFLOW-WEBHOOK.md). This slice is configuration only: no external delivery, automatic scheduling, operator retry, new schema, credential storage, lead creation, email send, or change to submission-deletion permissions.

## Form workspace

Open Inqivo > Forms > an existing form > Workflows. Form fields, Records and Workflows remain one form-specific workspace. The designer shows the exact published form version and the latest workflow version, with ordered cards, explicit keyboard-operable reordering and native Umbraco sidebar action/mapping editors. Removing an action, publishing or disabling a configuration, and discarding unpublished changes require native confirmation. A draft is kept in memory until publication; navigating away discards it only on confirmation through the existing form workspace. Archived or unpublished forms cannot publish workflow changes. A view-only user cannot open action editors or publish.

Two reserved configuration-only action types are initially available:
- Confirmation email: required recipient mapped to Email; optional name to ShortText (reserved, not interpolated in INQ-08D).
- INQ-08D notification email: zero field mappings; host-configured recipients. See [email delivery contract](WORKFLOW-EMAIL.md).
- Create lead: required name to ShortText; optional email to Email, telephone to Telephone, message to LongText.

Only current published field IDs of the declared kinds are available. No literal values, recipients, destinations, secrets or executable provider implementations are accepted. Labels are encoded as text. Other providers, settings and actual business effects remain gated.

## Independent permissions

Configure existing Umbraco group keys on the host for non-administrators. Empty lists grant nothing to them; any malformed entry or the empty GUID invalidates its allowlist. The existing native Inqivo section and whole-root Browse authorization are both mandatory on every request. Workflow view requires the view grant; management requires BOTH view and management grants. A non-administrator group with only management is denied. Native Administrators inherit both operation grants without host configuration per the [1 January 2027 owner decision](V1-ARCHITECTURE.md). Form editing and submission read/export/delete do not imply workflow access for other users. The separate group-management UI/preferences work is deferred; this slice follows the already established explicit configured-group convention.

```json
{
  "UMBFY": {
    "Inqivo": {
      "Workflows": {
        "ViewGroupKeys": [],
        "ManageGroupKeys": []
      }
    }
  }
}
```

## Management API

Authenticated same-origin Umbraco Management API under `/umbraco/management/api/v1/umbfy/inqivo/workflows/{siteRootKey}/{formId}`.

- GET returns scoped designer metadata only: current publication, latest workflow version, whether the latest configuration belongs to that publication, allowed action descriptors, published fields, action bindings, manage capability, archive state and deliveryEnabled (false unless the site has an explicitly enabled email policy and processor allowlist). No visitor data, secret, or execution diagnostics in this designer response; INQ-06B provides the separate [read-only diagnostics API](WORKFLOW-DIAGNOSTICS.md).
- POST `/publish` accepts exactly `formVersionId`, `expectedWorkflowVersion`, `actions`. Actions contain stable GUID `id`, `providerAlias`, ordered `bindings` of `name` and `fieldId`; reject unknown or duplicate JSON properties, malformed/oversized payloads, unsupported aliases and incompatible mappings. A zero expected version is required for initial publication. The writer rechecks exact publication and workflow version under the existing transactional form-row fence. No update/delete path for immutable versions. Empty actions explicitly disables configuration for future submissions; prior execution rows remain intact. No configuration automatically carries over to a new form publication.
- 401/403 for unavailable authentication or grant/scope; 404 for missing/foreign form within the requested authorized root or unavailable archived publication; 400 for invalid mapping/request; 409 for stale state or corrupt saved configuration. No-store responses.

The existing atomic submission enqueue creates pending execution records for new submissions only when a nonempty configuration is explicitly published. Existing submissions are not backfilled. Pending records are not automatically processed; disable affects future submissions only. Existing retention, erasure and audit semantics remain unchanged.

## Acceptance

Both supported Umbraco channels and both host database providers: exact scoped reads and writes, native permission combinations (including management without view), stale publication/version rejection, strict mappings, immutable disable and no inheritance. Browser validation exercises the actual workspace, native action sidebar, ordering, cancel/remove, publish/disable confirmations, read-only and denied capabilities; evidence is produced by the existing CI harness. No release or merge to develop is authorized by this slice.
