# INQ-08D — Opt-in native email delivery

Notification email and submission confirmation are the first concrete scheduled actions. The form workflow designer publishes ordered actions against immutable form versions. Notification addresses live only in host configuration, not form mappings. A confirmation uses only the validated, published Email field mapped to `recipient`. The existing optional name mapping is accepted for compatibility but not interpolated into the fixed V1 plain-text template. No submission values, links, attachments or custom templates appear in the message body.

## Configuration

Both the existing processor allowlist and an independent site delivery opt-in are required. The following example uses a placeholder root GUID and example addresses; replace them and configure Umbraco's normal SMTP settings with a valid From address. Keep disabled until all nodes run the new package, the sender and site configuration are reviewed, and the site owner approves actual mail delivery.

```json
{
  "UMBFY": {
    "Inqivo": {
      "WorkflowProcessor": {
        "Enabled": false,
        "SiteRootKeys": ["00000000-0000-0000-0000-000000000001"]
      },
      "WorkflowEmail": {
        "Sites": {
          "00000000-0000-0000-0000-000000000001": {
            "Enabled": false,
            "ConfirmationEnabled": false,
            "NotificationRecipients": ["team@example.invalid"]
          }
        }
      }
    }
  }
}
```

The notification action requires 1–5 unique valid mailbox addresses. An empty list disables notifications. Confirmations require explicit `ConfirmationEnabled: true`. Invalid addresses or malformed policy disable the site policy. The native Umbraco SMTP sender is used with notifications/SMTP pickup-directory delivery disabled; no transport probing during claims and no secrets stored by Inqivo. The default Umbraco SMTP sender is awaited directly. Hosts replacing the native sender/client must preserve the same single-attempt synchronous-to-completion semantics; a custom sender that queues, retries or logs visitor values is outside this contract. Separate configured recipients of a notification are visible to one another in its To header. A successful checkpoint means the transport returned successfully, not proof of delivery to a recipient's inbox.

## Reliability and erasure

- The worker checks the live top-level root, receipt scope, exact immutable form and workflow version, bounded canonical submission snapshot and consent evidence, due state, lease identity and current delivery policy. No executable policy means no new claim.
- Under the same form fence as submission erasure, record `EmailDispatchStarted` against the running step and execution before handing off email. This uses the existing failure-code columns; no schema change. Commit and dispose the database scope before doing SMTP I/O.
- Once the reservation commits, the dispatch is considered in flight. Erasing the receipt before that reservation prevents sending; erasure after reservation deletes local data and history but cannot recall the reserved/in-flight external message, including the brief interval before handoff. No checkpoint recreates erased records. External mail systems and recipient inboxes are outside Inqivo retention.
- A returned success advances the ordered workflow; an exception, abandoned dispatch, expired marked lease or uncertain result terminates the execution as `EmailOutcomeUnknown`. No new attempt is made for the reserved step, even on another node. A lease lost after reservation may delay the terminal checkpoint until a later enabled scan. There is no guarantee of exactly-once external delivery. Inqivo deliberately prioritizes not resending over retrying a potentially accepted message.
- The worker awaits the native API (which does not accept a cancellation token), never starts another send for that reservation and does not detach an in-flight task on shutdown. An unusually slow SMTP call can delay that host's next cycle; configure the host SMTP service appropriately. Other nodes cannot re-send the marked lease.
- Execution diagnostics remain metadata only. No SMTP exception, address, body, raw values, credential, or transport response is persisted in Inqivo. The UI displays dispatch-started and unknown outcomes, with no operator retry.

## Verification

Use the existing SQLite and SQL Server real-host regression suites across Umbraco 17/18. Verify initial opt-out/no claim, ordered notification and mapped confirmation, fixed non-sensitive contents, durable marker before fake transport, stale lease, repeated reservation, ambiguous or expired dispatch, erasure before reservation and erasure after reservation. No test or deployment sends live email. No webhooks, contact/lead automation, operator retry, retention, schema, permission or licensing changes.
