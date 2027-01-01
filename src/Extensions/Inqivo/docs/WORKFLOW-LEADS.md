# INQ-08E — Source-owned lead automation

Owner approved 1 January 2027: execute the existing create-lead action only for explicitly enabled sites. Create one new contact and New lead from an immutable accepted submission, with no automatic matching or merging. Track provenance additively and erase the generated pair with the original submission. Do not reuse source-owned records for unrelated submissions or leads. No new permissions, licensing, external delivery or automatic retention.

## Enablement

Both the existing host worker allowlist and a site-specific lead automation opt-in are required. Use actual top-level document keys, and do not enable on any node until all nodes run the upgraded package and the site's form/privacy notice describes the CRM processing. This example is disabled:

```json
{
  "UMBFY": {
    "Inqivo": {
      "WorkflowProcessor": {
        "Enabled": false,
        "SiteRootKeys": ["00000000-0000-0000-0000-000000000001"]
      },
      "WorkflowLead": {
        "Sites": {
          "00000000-0000-0000-0000-000000000001": {
            "Enabled": false
          }
        }
      }
    }
  }
}
```

- A configured create-lead action is not an executable provider without this policy and a verified live root. No attempt is consumed while unavailable. No automatic backfill from submissions without an immutable queued workflow. Previously queued valid actions become eligible if the host enables the policy.
- The immutable publication and canonical consent/field snapshot are revalidated under the source form fence. Required ShortText name must be nonblank and at most 200 characters; mapped Email and Telephone are optional, validated against the accepted snapshot and CRM lengths (254 and 50). Missing/oversized required or incompatible values fail without creating records. The optional historical LongText message binding remains accepted but is never copied; original values remain in Records with independent read permission.
- The action is local only, never uses the email transport or pure metadata executor. A new contact, New lead, identity-only association, metadata-only WorkflowCreated activity (system actor, not publisher impersonation), origin and successful checkpoint commit in the same transaction. A failed checkpoint rolls back the new CRM rows. Recovery uses the bounded existing lease/attempt rules; no partial committed action and no duplicate pair on concurrent hosts.
- Repeated create-lead actions for one submission are idempotent, including after manual deletion of the generated lead/contact. A pre-existing independent manual association is not overwritten; the step fails permanently.

## Provenance and privacy

The additive `umbfyInqivoWorkflowLeadOrigin` table stores the source submission, site root and generated contact/lead GUIDs only. Unique source, contact and lead indexes and the original submission FK prevent duplicate ownership. There are intentionally no FKs to the generated CRM rows: provenance survives their independently authorized manual deletion as a replay tombstone until source erasure. No copied values, actor identities or message data are stored in provenance or workflow diagnostics.

- The same source can own one pair. Generated contact cannot be attached to other leads; generated lead cannot change/detach its original contact or associate with unrelated submissions; its source relationship cannot be manually removed or transferred. Other manual CRM relationships continue unchanged. Owners may edit generated names, contact details, status, notes, assignment and follow-up using existing permissions, but those records remain source-owned.
- Erasing the source submission first prevents creation; after creation the independently authorized source deletion transaction removes its generated lead, contact, notes, assignment, follow-up, activity and association, then the origin and original receipt. It removes the workflow queue/history and retains only the existing metadata-only submission erasure audit. No generated record is recreated by a stale worker. Independent CRM records are not erased. Manual lead deletion still preserves the original receipt and contact; if the contact remains, deleting its source subsequently erases it. A source-owned contact cannot be detached while its generated lead remains; delete that lead or erase the source first.
- All ownership checks are server-side; source-owned detail UI marks the record and omits relationship-changing actions, and the confirmed submission erasure warning describes the cascade. An inconsistent foreign/shared origin fails closed rather than deleting independent data. Do not enable during mixed-version rolling deployment: earlier nodes have no origin guards. Before a downgrade, finish/erase generated data under upgraded code; older versions cannot enforce the approved source ownership policy. No retroactive classification of independent records.
- Existing scope and separate native lead/submission access grants remain unchanged. The browser receives no origin IDs beyond the already authorized relationships and no copied submission message. A lead viewer can view CRM fields under the existing lead grant, not arbitrary submission or consent values. Do not claim automatic legal compliance.

## Verification

Existing Umbraco 17/18 SQLite/SQL Server host matrix: fresh/upgrade migration, disabled and allowed policy, source-scoped canonical mapping, atomic success and failed checkpoint rollback, duplicate-action idempotency, manual association conflict, stale/foreign lease, source erasure before and after workflow, no unrelated sharing, manual deletion tombstone, independent data preservation. Browser verifies policy status, action mapping and existing permission/erasure journeys; no actual production worker enablement. No new public endpoints or additional package dependencies.
