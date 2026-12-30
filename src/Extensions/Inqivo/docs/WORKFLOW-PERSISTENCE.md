# INQ-05A — Workflow persistence foundation

**Owner decision (30 December 2026, INQ-OD-02 continuation, issue #307):** approve immutable form-scoped workflow versions, durable outbox, execution/step ledger and additive host-database migration. External delivery remains disabled. Existing deletion permissions and metadata-only audit remain unchanged. This slice creates the persistence substrate, not an activated workflow engine.

## Schema

Append `inqivo-workflow-persistence-v1` after `inqivo-submission-erasure-v1`. Do not modify existing migration steps or data. Create parents before children, with the same existence guards used for earlier package migrations. All four tables use client-generated GUID primary keys, existing Umbraco NPoco conventions and non-cascading foreign keys on SQLite and SQL Server.

| Table | Columns | Constraints/indexes |
| --- | --- | --- |
| `umbfyInqivoWorkflowVersion` | id, formId, formVersionId, versionNumber, schemaVersion, definitionJson, publishedUtc, publishedBy | FK to form and exact immutable form version; unique (formId, versionNumber), index on formVersionId |
| `umbfyInqivoWorkflowExecution` | id, submissionId, workflowVersionId, status, attemptCount, createdUtc, updatedUtc, completedUtc?, failureCode? | FK to submission and workflow version; **unique submissionId**, index on workflowVersionId |
| `umbfyInqivoWorkflowOutbox` | id, executionId, availableUtc, leaseToken?, leaseExpiresUtc? | FK to execution; unique executionId, due index (availableUtc, leaseExpiresUtc, id) |
| `umbfyInqivoWorkflowStep` | id, executionId, actionId, stepNumber, status, attemptCount, updatedUtc, completedUtc?, failureCode? | FK to execution; unique (executionId, actionId) and (executionId, stepNumber) |

One ordered workflow execution per accepted submission is the V1 persistence model, not one execution per action. Step records are independently checkpointed logical actions; the queue is one replaceable work item per execution. Stable execution/action IDs support future idempotency; a new claim uses a new random lease token. The execution row and checkpoints are retained when the queue entry is removed on completion, except explicit submission erasure. UTC timestamps and GUIDs are server-owned. No provider responses, destination addresses, submitted values, consent copies, secret material, or free-text error messages are stored in the execution, queue or checkpoints. Failure codes are nullable integers, not arbitrary user/provider messages. The version's JSON column reserves space for configuration only (never a visitor payload); its typed schema, allowed settings, field mappings, size limits, state/code semantics and validation are **not** activated or exposed in this slice. The synthetic migration tests deliberately exercise the opaque column without defining a provider contract.

A workflow version is an append-only application snapshot bound to an exact published form version. The unique form/version number prevents duplicate version identity. No production writer/update/delete path or activation pointer is introduced; this is not database-trigger enforcement against arbitrary administrative SQL. A later versioned configuration service must validate the entire configuration against the referenced form publication and preserve prior versions. It must allocate the next number while holding the form-row fence and never alter an existing snapshot.

Execution scope is derived through its mandatory submission, and configuration scope through its form. The individual foreign keys prevent orphans but cannot alone prove that the workflow version belongs to the submission's exact site/form/publication. Before enqueue or a worker is enabled, server code must verify all relationships under the existing form-row write fence and use scope-constrained reads. Invalid/corrupt relationships must fail closed. No default/global scope or client-supplied identity is trusted.

## Runtime boundary

- No workflow configuration editor, publication route, automatic queue producer, worker, provider, external delivery, scheduler, operator retry, new API, grant, subscription key or credentials are registered.
- Existing forms, submissions and consent remain unchanged; adding a workflow snapshot alone does not activate it. Existing submissions are not backfilled. The next approved slice will atomically produce an execution plus queue entry in the existing acceptance transaction for the selected immutable snapshot, respecting idempotency and rollback. No network call occurs in acceptance.
- The due index and lease token/expiry make compare-and-set claims and stale-token fencing possible. The host tests prove those SQL capabilities; they are **not** an implemented lease/recovery worker. Implement and test multi-node claims, retry counters/backoff, restart, checkpoint resume, dead-letter and explicit retry before enabling work. At-least-once external delivery requires provider-specific deduplication, not an exactly-once claim.
- No new licensing or package dependencies; no automatic retention or retroactive processing.

## Erasure integration

Under the same validated site/form/submission lookup and form-row writer fence used by INQ-04C.3, remove that submission's queue and step rows, then execution, consent and submission, and insert the original metadata-only audit/replay record within one transaction. Failure rolls back everything. Keep independent workflow configuration snapshots, other submissions/executions and forms. The read/export/delete permission resolvers, API routes and audit contract are unchanged. There is no active worker to race this operation in INQ-05A.

Worker enablement requires an explicit erasure coordination design: claims/enqueue must use the agreed lock order and verify submission still exists; an erased submission cannot be re-queued, and stale leases must never advance or deliver work. The owner must approve policy for in-flight external side effects before external delivery is allowed. Already delivered external copies remain outside local erasure.

## Validation

- Dedicated migration workflow on Umbraco 17 and 18 × SQLite and SQL Server, exact table set, real FK/unique constraints, migration replay including existing snapshots and queue/checkpoints, prior-state upgrade including existing submission/consent/audit rows, and earlier upgrade paths.
- Real database capability checks for due claims, expiry and stale-token fencing; incomplete transaction rollback of a synthetic submission/execution/queue; no live auto-enqueue even with a stored workflow snapshot.
- Extend existing erasure regression tests to prove permitted erasure removes only the target workflow rows, wrong scope cannot mutate, audit failure restores workflow records, configuration snapshot remains, and replay stays blocked.
- Existing foundation and real-browser workflows verify unchanged API, permission and visitor acceptance contracts. No new UI is introduced in this slice.
