import { describe, expect, it } from "vitest";
import { headerAttention, headerLabel, preferredHeaderTab, unreadBadge } from "./collaboration-header.model.js";

describe("Unified Collaboration header", () => {
  it("keeps the current tab when there are no unread messages or conflicts", () => {
    expect(preferredHeaderTab("team", "none", 0)).toBe("team");
    expect(preferredHeaderTab("changes", "unavailable", undefined)).toBe("changes");
  });

  it("surfaces unread messages even when presence is unavailable", () => {
    expect(preferredHeaderTab("team", "unavailable", 2)).toBe("messages");
    expect(headerLabel(2, "unavailable")).toBe("Collaboration (2 unread)");
    expect(headerLabel(undefined, "unavailable")).toBe("Collaboration");
  });

  it("prioritizes conflict review without losing the unread badge or accessible warning", () => {
    expect(preferredHeaderTab("messages", "conflict", 4)).toBe("changes");
    expect(preferredHeaderTab("team", "remote", 0)).toBe("changes");
    expect(headerLabel(4, "conflict")).toBe("Collaboration (4 unread) — conflict risk");
    expect(headerLabel(0, "remote")).toBe("Collaboration — new version available");
  });

  it("distinguishes live editing awareness from a persisted revision change", () => {
    const attention = headerAttention({ attention: "remote", conflict: undefined });
    expect(attention).toBe("editing");
    expect(preferredHeaderTab("changes", attention, 0)).toBe("team");
    expect(preferredHeaderTab("team", attention, 1)).toBe("messages");
    expect(headerLabel(0, attention)).toBe("Collaboration — other editors active");
  });

  it("only counts unread messages, never online collaborators", () => {
    expect(unreadBadge(undefined)).toBeUndefined();
    expect(unreadBadge(0)).toBeUndefined();
    expect(unreadBadge(9)).toBe("9");
    expect(unreadBadge(99)).toBe("99");
    expect(unreadBadge(100)).toBe("99+");
  });
});
