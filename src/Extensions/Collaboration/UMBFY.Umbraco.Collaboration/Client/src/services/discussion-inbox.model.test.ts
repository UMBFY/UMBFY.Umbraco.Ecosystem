import { describe, expect, it } from "vitest";
import { discussionLink, groupConversations, newUnreadEvents, inboxEventLabel, type InboxItem } from "./discussion-inbox.model.js";

const item = (key: string, threadKey: string, read = false, createdUtc = "2026-12-26T10:00:00Z"): InboxItem => ({
  key, threadKey, read, createdUtc, resourceKind: "content", resourceKey: "r", resourceName: "Article", eventType: "reply",
});

describe("discussion message presentation", () => {
  it("distinguishes upcoming and overdue task notifications", () => {
    expect(inboxEventLabel("task-due")).toBe("Task due soon");
    expect(inboxEventLabel("task-overdue")).toBe("Task overdue");
  });
  it("groups notifications by the discussion and counts only unread events", () => {
    const groups = groupConversations([item("1", "a"), item("2", "a", true), item("3", "b")]);
    expect(groups).toHaveLength(2);
    expect(groups[0].latest.key).toBe("1");
    expect(groups[0].unread).toBe(1);
    expect(groups[0].notifications).toHaveLength(2);
  });
  it("does not toast old inbox contents on initialization or when an old message reappears", () => {
    const original = item("1", "a");
    expect(newUnreadEvents(undefined, [original])).toEqual([]);
    expect(newUnreadEvents([original], [item("2", "a", false, "2026-12-25T00:00:00Z")])).toEqual([]);
    expect(newUnreadEvents([original], [original])).toEqual([]);
    const incoming = item("3", "a", false, "2026-12-26T10:01:00Z");
    expect(newUnreadEvents([original], [incoming, original])).toEqual([incoming]);
  });
});

describe("discussion workspace navigation", () => {
  it("opens the persisted language even when the navigation hint differs", () => {
    const key = "d40c6c5f-b9e5-4925-b14f-59894828ee02";
    const thread = "f40c6c5f-b9e5-4925-b14f-59894828ee02";
    const variant: InboxItem = {
      ...item("1", thread), resourceKey: key,
      property: {
        target: { propertyKey: key, propertyName: "Summary", propertyAlias: "summary",
          culture: "ar-SA", navigationCulture: "en-GB", orphaned: false },
        requestType: "note", isAssignee: false, status: "open", availableActions: [],
      },
    };
    expect(discussionLink(variant)).toContain("/ar-SA/view/collaboration-discussions#discussion=" + thread);
    expect(discussionLink({ ...variant, property: null })).toContain("/invariant/view/collaboration-discussions");
    expect(discussionLink({ ...variant, property: null, resourceCulture: "ar-SA" })).toContain("/ar-SA/view/collaboration-discussions");
    expect(discussionLink({ ...variant, resourceKind: "media" })).toContain("/invariant/view/collaboration-discussions");
  });
});
