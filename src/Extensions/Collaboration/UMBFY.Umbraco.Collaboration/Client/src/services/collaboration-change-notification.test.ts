import { describe, expect, it, beforeEach, afterEach, vi } from "vitest";
import {
  claimChangeNotificationPresentation,
  formatChangeNotificationMessage,
  type CollaborationChangeNotification,
} from "./collaboration-realtime.client.js";

describe("Collaboration change notification formatting", () => {
  it("formats saved and published messages", () => {
    const base: CollaborationChangeNotification = {
      eventId: "e1",
      resourceKey: "content:aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      resourceType: "content",
      resourceId: "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
      displayName: "About Us",
      changeType: "Saved",
      actorKind: "User",
      actorKey: "u1",
      actorDisplayName: "John",
      occurredAt: new Date().toISOString(),
    };

    expect(formatChangeNotificationMessage(base)).toBe("About Us was saved by John.");
    expect(
      formatChangeNotificationMessage({ ...base, changeType: "Published" }),
    ).toBe("About Us was published by John.");
  });

  describe("cross-tab dedupe", () => {
    const store = new Map<string, string>();

    beforeEach(() => {
      store.clear();
      vi.stubGlobal("localStorage", {
        getItem: (key: string) => store.get(key) ?? null,
        setItem: (key: string, value: string) => {
          store.set(key, value);
        },
        removeItem: (key: string) => {
          store.delete(key);
        },
      });
    });

    afterEach(() => {
      vi.unstubAllGlobals();
    });

    it("claims an event once across tabs", () => {
      expect(claimChangeNotificationPresentation("evt-1")).toBe(true);
      expect(claimChangeNotificationPresentation("evt-1")).toBe(false);
      expect(claimChangeNotificationPresentation("evt-2")).toBe(true);
    });
  });
});
