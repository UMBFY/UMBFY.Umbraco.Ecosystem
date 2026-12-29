# User guide

UMBFY Collaboration helps Umbraco editors see who else is working nearby so accidental overwrites are less likely. It provides advisory editorial coordination, not employee monitoring, automatic content edits or a native publishing approval gate.

## Online users

When you are signed into the backoffice, Collaboration shows who else is online. Away state appears after a short period without activity.

## Resource awareness

Opening a content or media item shares that you are on that resource with teammates who can also access it. You will not see resources you are not allowed to browse in Umbraco.

## Editing indicators

Teammates may see Viewing, Editing, or Unsaved changes indicators for the current resource when privacy settings allow editing state.

## Change notifications & conflict awareness

If someone else saves a change to the resource you have open, Collaboration can surface a remote-change or conflict-risk notice so you can review before overwriting.

## Collaboration header

Open the single Collaboration icon in the backoffice header. A red badge shows unread messages (not the number of online users). Use the connected Messages, Changes and Team buttons to switch views.

- **Messages:** mentions, replies and request notifications, with All / Unread filters and replies in the native activity sidebar.
- **Changes:** active field change requests you assigned or received, even after their notifications have been read. Open a request to update its status or navigate to its property.
- **Team:** live Team Pulse, with online users and current-resource collaborators prioritized.

A remote change or conflict warning appears above all three tabs with Review latest and Dismiss actions. Dismissing a notice only hides the local conflict alert; it does not change content or erase discussion history. Clicking a resource-focused Team Pulse entry opens the Team tab.

Field requests track editorial feedback; they do not automatically edit or publish content.

## Multiple tabs

Multiple tabs for the same user are supported. Each tab is a session. Saving in one tab can update conflict state in your other tabs on the same resource.

## Reconnect

If the realtime connection drops, Collaboration reconnects quietly and restores your last resource/activity claim when possible. Brief disconnects should not require a full page reload.

## Privacy

- Display names come from Umbraco user data — **never email fallback**.
- Resource names and editing state can be limited by configuration.
- Umbraco content/media permissions always apply.

## What is NOT retained by presence

Collaboration presence is **ephemeral**:

- No navigation history store
- No editing-duration analytics
- No productivity / monitoring metrics
- No hidden database migrations for awareness state

When sessions expire or you sign out, presence entries disappear after TTL cleanup.

## Redis / multi-node

Editors do not configure Redis. Ask your administrator to enable distributed mode only when the site runs on multiple nodes. See administrator docs: [redis.md](redis.md), [multi-node.md](multi-node.md).


## Collaboration dashboard (V2 preview)

Open **Collaboration** in Content or Media. Use the **Overview**, **Inbox**, **Discussions**, **Tasks** and **Activity** navigation tabs to switch within the same dashboard. Overview shows your accessible editorial work; Inbox shows your notifications; Discussions lists accessible threads; Tasks shows assignments and the task board. The selected view is retained on refresh. Older Collaboration inbox bookmarks redirect automatically.

## Discussion activity (V2 preview)

Open the Collaboration workspace on a saved content or media item. Use **New discussion** to open the sidebar, choose the saved language if applicable, enter a message and optionally mention an editor. The workspace remains a clean filtered list. Selecting any discussion or task opens its activity sidebar; replies, permitted status changes and authors’ comment edits/removals happen there. Close the sidebar to return to the list. Inbox, Discussions, Tasks and the header use the same activity view. A direct discussion link opens the corresponding activity sidebar.

## Editorial tasks (V2 preview)

1. Open a saved content/media item and select **Collaboration → New task**. Enter title, description, priority and optional due date. On multilingual documents, choose the saved language (the workspace defaults to its current variant). For invariant content or media, there is no language selector. A new discussion or task applies only to the selected language; create another separately for another language. Then select **Add assignee**: the sidebar lists the users who can open the item in that language, with their user groups. Select one and choose **Choose**, or search by name first.
2. For a specific field, use **Field discussions / request change**. Existing assigned field requests appear in Tasks automatically, retaining their exact resource and property link.
3. Open the **Collaboration** dashboard and choose **Tasks**. Select **New task** to choose a saved content or media item using the native picker. Creation and editing open a sidebar, with the selected resource, assignee picker, priority buttons, optional due date and actions at the bottom. Use **My tasks**, **Assigned by me**, or **Both**; filter by status, search or overdue. List and Board display the same paginated result. Board counts reflect only the current page.
4. Open a task to see its activity and use permitted actions. The assignee starts or submits work for review; the creator may resolve, request further changes, cancel, reopen, or edit active task details. An administrator with access to the item can do the same for the creator, for example after that person has left: open the task from **Discussions**. Reassigning resets the task to To do. No task action saves or publishes content.
5. Assignment and committed status/detail updates are available in Messages; active requests also appear in Changes independently of read status. Due dates are local calendar dates. Overdue is evaluated against the current user's local day. In-app deadline reminders and personal preferences are available as described below.

The **Entire item** label means the discussion or task is resource-wide; **Shared field** means the field value is invariant across languages; **Language: en-GB** (or another culture code) means it applies only to that saved page or field variant. Existing item-wide discussions and tasks remain visible across permitted languages; they are not reassigned or duplicated. These labels appear in the lists, board, inbox, header and activity sidebar. Open property navigates to the saved variant and field, not the language currently open.

Native resource and language access is rechecked, including when assigning editors, searching mentions, receiving reminders and reopening a conversation. A global task starts with a resource selection and requires one of the saved permitted languages if multiple are available. Review and resolution stay within the originally selected scope; editing task details does not change its language. Losing access removes the task from lists and prevents opening or editing it. The author cannot grant content access by assigning a task.

### Deadline reminders

Tasks with a due date automatically receive an in-app reminder when approaching the deadline and another if overdue.
The current assignee sees **Task due soon** or **Task overdue**, the task title and due date in Inbox; the header Messages app opens the same task conversation, and an online recipient receives a deadline notification peek.
Mark reminders read/unread or dismiss them like other notifications. Dismissed reminders do not reappear for that same deadline and stage.
Completing, cancelling, reassigning or rescheduling the task removes stale reminders from the inbox. Site administrators can configure the lead time, time zone and enablement in [Configuration](configuration.md).

### Deadline highlights

Active tasks with past deadlines have a red **Overdue** indicator; tasks due on the current calendar day have an amber
**Due today** indicator, and those due within the next three days display **Due tomorrow** or **Due in 2/3 days**.
The list, board, Inbox, header Messages/Changes, the content/media workspace and task details use a subtle tinted surface and explicit labels.
Completed or cancelled tasks, those without a date, and deadlines more than three days away remain neutral.
The display uses the editor’s local calendar (like the overdue filter); the configurable site-wide notification
schedule is separate and has not changed. The display refreshes when an open view crosses into a new calendar day.

### Reviewing saved changes

When another editor saves a currently open item, Collaboration highlights the **Changes** tab in the header. Select **Review changes** to open a sidebar: the original saved field, your draft and the latest saved field are shown together when supported. Both-edited fields appear first; shared fields and the selected permitted language are included. A complex editor, segment, missing field or oversized value is marked for manual review rather than interpreted or overwritten. The panel does not compare every native metadata change, block or language.

Use **Copy your text** when you need to preserve a supported text edit, then **Return to editing** to manually reconcile in the original field. **Reload saved version** is optional and requires explicit confirmation if the workspace is dirty. Opening, refreshing or closing the sidebar does not save or discard anything. If the item, language, revision, or workspace changes during review, refresh the comparison. Native save and publish remain available; this is advisory, not a lock or automatic merge.

## Optional edit reservations

If enabled by an administrator, open the Collaboration header → Team while editing a saved item. Reserve editing, extend your reservation, or release it when finished. Other authorized editors see the owner and expiry within approximately ten seconds in a visible tab. A reservation is scoped to a document's current saved language, or the invariant content/media item. The owner can extend it; administrators with access to the item can release it. The lease expires even if a browser crashes. When automatic renewal is enabled, a visible, recently active editing tab extends its own lease near expiry; viewing, idle/hidden tabs and ambiguous variant routes do not renew. Closing the Team popover does not stop active editing renewal. Reservations never prevent native edit, save, or publish. This is coordination, not exclusive locking.

## Team Workspace Overview

In Content or Media → Collaboration → Overview, see up to three entries in each of My active tasks, Awaiting my review (tasks you created), Open discussions, and Recent notifications. The counts describe the returned page, not site-wide analytics; a plus indicates more accessible entries. Click a row to open the same native activity sidebar used by Tasks and Inbox. The buttons open the corresponding filtered list. Refresh reloads all four queues; an unavailable queue reports an error independently. Existing Discussions, Tasks and Inbox bookmarks continue to work. Team Pulse stays in the header. No separate review or activity-history database is created.
