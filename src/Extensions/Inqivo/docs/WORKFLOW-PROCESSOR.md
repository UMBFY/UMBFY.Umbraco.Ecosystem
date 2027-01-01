# INQ-08C — Opt-in host workflow processor

**Owner approval: 31 December 2026 (issues #307/#310, feature/inqivo).** Register a bounded host background loop, disabled by default, using existing database leases and verified site scope. Never claim a valid action without a registered executable metadata handler. This is infrastructure only, not production email, contact/lead automation or webhook execution. No new tables, access grants, APIs, settings UI, package dependencies, licence or retention changes.

**Subsequent extensions:** [email delivery](WORKFLOW-EMAIL.md), [source-owned lead automation](WORKFLOW-LEADS.md) and [signed webhook delivery](WORKFLOW-WEBHOOK.md) add independently opted-in executable action policies. The INQ-08C metadata-only design below is retained as the original milestone contract.

## Host configuration

The processor reads host configuration each tick. No form field, browser request, backoffice user, or untrusted value can select scheduled site roots. Absent, disabled, malformed, duplicate, empty or oversized configured site lists fail closed. An explicitly enabled configuration requires 1–32 unique nonempty Umbraco content-root GUIDs. Each selected document is resolved again each cycle and must still be a live top-level root. A missing, moved or trashed root is skipped. There is no implicit all-sites mode.

```json
{
  "UMBFY": {
    "Inqivo": {
      "WorkflowProcessor": {
        "Enabled": false,
        "SiteRootKeys": []
      }
    }
  }
}
```

Do not enable actual external delivery from this setting. In this milestone no supported executable handlers are shipped, so even an enabled and valid host configuration leaves the queued receipts untouched. Configuration-only action descriptors (including confirmation email and create lead) are not executable implementations.

## Processing and isolation

- Host loop polls every 30 seconds after application startup, checks Umbraco runtime level Run and honors shutdown cancellation. Each root runs in its own scope. A tick skips roots still running on this host, with at most 32 concurrent iterations across configuration changes. Shutdown awaits outstanding sends. An invalid root, disabled configuration or empty executor catalog causes no workflow database write. A site-level failure does not stop processing other sites or render/submission requests.
- A validated immutable per-scope metadata executor registry requires an existing descriptor, unique alias and matching handler. Its interface is package-internal and explicitly pure, synchronous, fast and without I/O or side effects. No actual business-action provider is registered. It must not be used for future SMTP, HTTP or business writes.
- Use the existing scope-constrained scan and form-first fence. Scan at most one 32-candidate page per site per tick; at most one step can advance per site per tick. Restart at page one after a claim. Otherwise rotate candidate pages so valid unavailable items cannot indefinitely hide a later runnable action in a stable queue. Recheck ownership, form publication, workflow snapshot, checkpoint, due state and executor availability under the existing claim transaction before creating a lease or consuming an attempt. Unavailable valid actions retain their state and counters, including expired leases; invalid stored plans use the existing fail-closed ledger rules. If queues change between scans, the next rotation starts at the first page again.
- Existing 60-second UTC leases, random fencing tokens, ordered checkpoints, bounded retries, terminal dead-letter, erasure serialization and immutable receipts remain authoritative. Concurrent hosts may scan the same root; only the database-winning lease can checkpoint. No scheduler dependency, in-memory work queue, global administrator grant, or network operation.
- Cancellation is checked between scopes and before claiming; a transaction already in progress completes or rolls back with the existing fence. A stopped host does not recreate erased work. Failure messages are fixed operational text without site IDs, raw SQL, secrets, submission values or arbitrary exceptions.

## Commercial execution gate (INQ-09D.2)

The [licensing execution contract](LICENSING.md#inq-09d2--scheduled-execution-contract) extends the availability predicate: native emails stay Free; other registered actions require advanced workflow entitlement, with additional CRM/webhook keys where applicable. Paid steps cannot consume attempts while unavailable. Recheck entitlement after the claim and the snapshot expiry inside the form fence before a paid side effect. If the current claim is still owned and unstarted, it is returned to pending and only its new attempt is reversed. Existing committed external-dispatch reservations are never refunded or repeated. Public acceptance, independent host opt-ins, worker cadence and the persisted schema remain unchanged.

## Verification

Unit coverage for disabled/invalid/oversized configuration and descriptor/executor separation; real database host coverage for non-executable registration, live root resolution, absent handler preserving attempts, sequential checkpoints, and page rotation beyond unavailable candidates. Existing real-host regressions for concurrent lease claims, historical versions, restart, retry and erasure remain unchanged. Validate Umbraco 17 and 18 with SQLite and SQL Server and the existing browser/impact CI.

## Still gated

Before any delivery or other business effect, approve a concrete action-provider contract with verified immutable field mapping, protected configuration and idempotency, external I/O outside the form transaction, and explicit in-flight erasure policy. Built-in delivery, operator-initiated retry and automated retention remain disabled. No publication or integration-branch promotion is authorized.
