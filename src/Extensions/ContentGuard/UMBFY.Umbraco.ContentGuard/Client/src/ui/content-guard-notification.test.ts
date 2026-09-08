import { describe, expect, it, vi } from "vitest";
import {
  peekContentGuardNotification,
  type ContentGuardNotificationPeek,
} from "./content-guard-notification.js";

describe("Content Guard notification peek helper", () => {
  it("calls Umbraco peek(color, { data: { headline, message } })", () => {
    const peek = vi.fn();
    const notifications: ContentGuardNotificationPeek = { peek };
    const ok = peekContentGuardNotification(
      notifications,
      "positive",
      "Content Guard",
      "Dependency index rebuild completed successfully.",
    );
    expect(ok).toBe(true);
    expect(peek).toHaveBeenCalledTimes(1);
    expect(peek).toHaveBeenCalledWith("positive", {
      data: {
        headline: "Content Guard",
        message: "Dependency index rebuild completed successfully.",
      },
    });
    const args = peek.mock.calls[0];
    expect(args?.[1]?.data?.headline).toBeTruthy();
    expect(args?.[1]?.data?.message).toBeTruthy();
    expect(args?.[0]).not.toBeTypeOf("object");
  });

  it("failure notification includes headline and message", () => {
    const peek = vi.fn();
    peekContentGuardNotification(
      { peek },
      "danger",
      "Content Guard",
      "Dependency index rebuild failed. Review Content Health or logs for details.",
    );
    expect(peek.mock.calls[0]?.[1]?.data?.headline).toBe("Content Guard");
    expect(peek.mock.calls[0]?.[1]?.data?.message).toContain("failed");
  });

  it("never invokes peek with undefined data or missing headline/message", () => {
    const peek = vi.fn();
    expect(peekContentGuardNotification({ peek }, "positive", "", "msg")).toBe(false);
    expect(peekContentGuardNotification({ peek }, "positive", "Headline", "")).toBe(false);
    expect(peekContentGuardNotification(undefined, "positive", "H", "M")).toBe(false);
    expect(peek).not.toHaveBeenCalled();
  });

  it("swallows peek exceptions so SignalR callbacks stay alive", () => {
    const peek = vi.fn(() => {
      throw new Error("layout boom");
    });
    expect(
      peekContentGuardNotification({ peek }, "positive", "Content Guard", "ok"),
    ).toBe(false);
  });
});
