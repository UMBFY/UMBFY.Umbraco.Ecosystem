import { describe, expect, it } from "vitest";
import { groupConversations, newUnreadEvents, inboxEventLabel, type InboxItem } from "./discussion-inbox.model.js";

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
