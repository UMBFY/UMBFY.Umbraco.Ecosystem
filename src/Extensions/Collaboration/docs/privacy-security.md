# Privacy & security

UMBFY Collaboration is an **awareness** product for Umbraco teams, not employee monitoring.

## Guarantees (COL-09 retained)

- Backoffice authentication required (`BackOfficeAccess` on the hub).
- Resource visibility uses Umbraco content/media permissions.
- Unauthorized resource ids are denied without disclosure.
- Display names never fall back to email.
- Hub methods are throttled per connection.
- Client-controlled inputs are length-bounded.
- No navigation history, editing-duration analytics, or productivity metrics.
- Presence is ephemeral (TTL / disconnect cleanup).

## Stored discussions and tasks (V2 preview)

Unlike presence, these are kept in the site's own database (`umbfyCollaborationThreads`, `umbfyCollaborationComments`,
`umbfyCollaborationNotifications`, `umbfyCollaborationNotificationPreferences`, `umbfyCollaborationNotificationReceipts`):

| Stored | Contents |
| --- | --- |
| Discussions, replies, tasks | Text, title, priority, due date, status, times, the item and field they belong to, and the user key and display name of author and assignee |
| Notifications | Recipient key, the item and discussion, event type, time, read/dismissed. No text and no email address |
| Personal preferences | Recipient key and three booleans (mentions, replies and deadline reminders); accessible only to the authenticated editor |
| Minimal receipts | Recipient key, event key, thread key, notification key and event type; retain participant/reminder semantics, not inbox content or activity tracking |

| Event | What happens |
| --- | --- |
| An author removes a comment | Its text is cleared; author name and times stay, to keep the conversation readable |
| An item goes to the recycle bin | Its discussions are hidden and kept, because the item can be restored |
| An item is deleted for good, or the recycle bin is emptied | Its discussions, replies, tasks, notifications and receipts are deleted |
| A read or dismissed notification is older than the configured retention period | Its inbox row is removed; mention/reminder receipts retain minimal operational state. Unread notifications and actual discussion/task history are unchanged. |
| A user is disabled or deleted | Their text and display name stay. An administrator can finish or reassign their tasks |

Cleanup runs after Umbraco has deleted the item. If it fails, the delete still stands and the error is logged with the
item keys; it is not retried, so those rows need manual removal. The bounded notification cleanup worker expires read or dismissed inbox rows after 90 days by default, based on
UTC creation time. Operators may disable or change this policy. There is no automatic removal of one person's
text across all items: take this into account in the site's own retention policy.

Administrators can act for the creator of a task on items they may access. They cannot change or remove another
person's text.

## Privacy options

| Option | Default | Effect |
| --- | --- | --- |
| `Privacy:ShowResourceNames` | `true` | Authorized resource titles only |
| `Privacy:ShowEditingState` | `true` | Viewing/Editing/Unsaved indicators |

These switches cannot grant access beyond Umbraco permissions.

The assignee sidebar shows editors the display name and user groups of other active users who can open the same item. It never shows login names, email addresses or how many users were left out.

## Secrets

- Do not put Redis credentials in the package, docs with real values, or committed appsettings.
- Prefer `ConnectionStrings` + `ConnectionStringName`.
- Collaboration code paths must not log connection strings.

## Secure defaults

- Distributed Redis **off** by default.
- Fail-fast validation for invalid presence/distributed options.
- Deny unauthorized resource claims.

## Reporting

Use the UMBFY packages issue tracker: https://github.com/UMBFY/UMBFY-Packages/issues
