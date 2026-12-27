# User guide

UMBFY Collaboration helps Umbraco editors see who else is working nearby so accidental overwrites are less likely. It is **awareness only** — not monitoring software.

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

- **Messages:** mentions, replies and request notifications, with All / Unread filters and inline replies.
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

## What is NOT retained

Collaboration presence is **ephemeral**:

- No navigation history store
- No editing-duration analytics
- No productivity / monitoring metrics
- No hidden database migrations for awareness state

When sessions expire or you sign out, presence entries disappear after TTL cleanup.

## Redis / multi-node

Editors do not configure Redis. Ask your administrator to enable distributed mode only when the site runs on multiple nodes. See administrator docs: [redis.md](redis.md), [multi-node.md](multi-node.md).
