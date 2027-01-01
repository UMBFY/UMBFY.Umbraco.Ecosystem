# INQ-06B — secure read-only workflow execution diagnostics

Owner-approved 30 December 2026 (issue #308), targeting feature/inqivo after INQ-06A. Execution history is a view within the selected form's Workflows workspace, adjacent to Designer; never a separate top-level tree. It lists execution reference, state, historical form/workflow version numbers, attempt count, UTC timestamps and fixed failure code. The native sidebar fetches fresh authorized details and ordered checkpoints. An unavailable historical configuration shows explicit unavailability and never raw text or guessed action names. UTC date filters, status and exact execution ID search are bounded. Switching to history preserves an in-memory designer draft. All operations are GET-only.

## Independent view grant

Require the workflow view and independent diagnostics grants for the current authenticated Umbraco user, alongside native Inqivo section access and whole-root Browse authorization on every list/detail request. For non-administrators neither workflow management nor submission grants imply diagnostics. Native Administrators inherit both operation grants per the [1 January 2027 owner decision](V1-ARCHITECTURE.md). Diagnostics alone does not grant workflow editing or any submission capability. Missing/empty or malformed configured group keys fail closed for non-administrators, including empty GUIDs; group configuration follows the existing host allowlists. Group picker/preferences remain a separate deferred usability change.

```json
{
  "UMBFY": {
    "Inqivo": {
      "Workflows": {
        "ViewGroupKeys": [],
        "ManageGroupKeys": [],
        "DiagnosticsViewGroupKeys": []
      }
    }
  }
}
```

## Form-specific contract

Same authenticated Umbraco Management API and no-store as INQ-06A:
- GET `/umbraco/management/api/v1/umbfy/inqivo/workflows/{siteRootKey}/{formId}/executions`: `page` 1–10000 (default 1), `pageSize` 1–100 (default 25), optional exact `state` (pending/running/succeeded/deadLettered), `executionId` GUID, `from` inclusive and `before` exclusive ISO UTC dates. Stable descending created UTC and execution ID ordering. Authorized existing form returns empty for no matches; unknown/wrong-root form is not found in an authorized root.
- GET same path with `/{executionId}`: summary plus checkpoint number, validated historical registered action alias (or null), state, attempt count, updated/completed UTC and fixed failure code. A concurrent checkpoint/erasure invalidating the observed read fails closed; absent/erased/foreign executions return 404, stale/corrupt metadata 409. An unusable historical configuration suppresses all action aliases, while bounded valid checkpoint metadata remains visible.
- No return of submission ID, form field values/consent, mapped field IDs/labels, raw configuration, identities of visitors/publishers, queue/lease identifiers, tokens, retry scheduling, provider payloads, destinations, arbitrary errors, or secrets. Queries constrain execution → submission → exact form and site root → historical publication → workflow version on every read, including archived forms. No queue reads or mutation.
- Fixed failure codes: retryable, permanent, attemptsExhausted, invalidStoredDefinition; INQ-08D adds emailDispatchStarted (running reservation) and emailOutcomeUnknown (terminal ambiguous outcome); null otherwise. INQ-08F adds webhookDispatchStarted (running reservation) and webhookOutcomeUnknown (terminal ambiguous outcome). See [email delivery contract](WORKFLOW-EMAIL.md) and [webhook delivery contract](WORKFLOW-WEBHOOK.md). Never reveal raw exceptions. Unknown stored state/code/counter or structurally invalid checkpoints fail closed rather than presenting invented diagnostic data. Execution history is not a separate audit store. Existing transactional submission erasure removes dependent execution/checkpoint metadata, and later authorized reads cannot recover them.

No DB migration, new dependencies, retry route, operator mutation, hosted worker, scheduler, actual provider execution, external delivery, or changes to existing deletion/retention policy. The configuration-only descriptors remain inactive; queued executions created through new submissions are pending until an explicitly approved later execution milestone. No backfill.

## Acceptance

Dual Umbraco channels and SQLite/SQL Server: native grant isolation/revocation and root scope; exact form/publication binding, filters, historical/archived data, deterministic bounded reads, corrupt configuration redaction, wrong form/site/erasure, terminal/pending/running state and code mapping. Real browser public submission creates pending execution; approved operator views list, filters and native sidebar, checks denied users, and verifies erasure. Client labels and API expose no private data. No change authorizes release or merge.
