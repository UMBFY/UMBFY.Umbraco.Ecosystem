import { discussionWorkspaceVariant, type PropertyDiscussionView } from "./property-discussion.model.js";
import type { ResourceKind } from "./discussions-api.js";

import type { EditorialTask } from "./editorial-task.model.js";

export interface DiscussionTarget {
  resourceKind: ResourceKind;
  resourceKey: string;
  resourceName: string;
  threadKey: string;
  property?: PropertyDiscussionView | null;
  resourceCulture?: string | null;
  task?: EditorialTask | null;
  /** The activity is already opened from the affected workspace. */
  workspace?: boolean;
}
export interface InboxItem extends DiscussionTarget {
  key: string;
  eventType: "mention" | "reply" | "assignment" | "request-update" | "task-due" | "task-overdue";
  createdUtc: string;
  read: boolean;
}
export interface InboxPage { items: InboxItem[]; next?: string | null }
export const INBOX_PATH = "umbfy/collaboration/inbox";
const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export function discussionLink(item: DiscussionTarget): string | undefined {
  if (!GUID.test(item.resourceKey) || !GUID.test(item.threadKey)) return undefined;
  const variant = discussionWorkspaceVariant(item.resourceKind, item.property?.target, item.resourceCulture);
  const base = item.resourceKind === "content"
    ? "/umbraco/section/content/workspace/document/edit/" + item.resourceKey + "/" + variant
    : "/umbraco/section/media/workspace/media/edit/" + item.resourceKey + "/invariant";
  return base + "/view/collaboration-discussions#discussion=" + item.threadKey;
}

export interface InboxConversation {
  latest: InboxItem;
  notifications: InboxItem[];
  unread: number;
}

export function groupConversations(items: InboxItem[]): InboxConversation[] {
  const groups = new Map<string, InboxConversation>();
  for (const item of items) {
    const key = item.resourceKind + ":" + item.resourceKey + ":" + item.threadKey;
    const group = groups.get(key);
    if (group) {
      group.notifications.push(item);
      if (!item.read) group.unread++;
    } else {
      groups.set(key, { latest: item, notifications: [item], unread: item.read ? 0 : 1 });
    }
  }
  return [...groups.values()];
}

export function newUnreadEvents(previous: InboxItem[] | undefined, current: InboxItem[]): InboxItem[] {
  if (!previous?.length) return previous ? current.filter(item => !item.read) : [];
  const known = new Set(previous.map(item => item.key));
  const newest = Math.max(...previous.map(item => Date.parse(item.createdUtc)));
  return current.filter(item => !item.read && !known.has(item.key) && Date.parse(item.createdUtc) >= newest);
}

export function inboxEventLabel(type: InboxItem["eventType"]): string {
  if (type === "task-due") return "Task due soon";
  if (type === "task-overdue") return "Task overdue";
  return type === "assignment" ? "Content change requested" : type === "request-update" ? "Change request updated" :
    type === "mention" ? "You were mentioned" : "New discussion reply";
}
