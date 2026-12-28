import { describe, expect, it } from "vitest";
import "./status-badge.element.js";

describe("umbfy-em-status-badge", () => {
  it("renders status text with accessible role", async () => {
    const el = document.createElement("umbfy-em-status-badge") as HTMLElement & {
      status: string;
      updateComplete: Promise<unknown>;
    };
    el.status = "Running";
    document.body.appendChild(el);
    await el.updateComplete;
    const badge = el.shadowRoot?.querySelector(".badge");
    expect(badge?.textContent?.trim()).toBe("Running");
    expect(badge?.getAttribute("role")).toBe("status");
    expect(badge?.className).toContain("tone-running");
    el.remove();
  });

  it("maps verified to success tone", async () => {
    const el = document.createElement("umbfy-em-status-badge") as HTMLElement & {
      status: string;
      updateComplete: Promise<unknown>;
    };
    el.status = "Verified";
    document.body.appendChild(el);
    await el.updateComplete;
    expect(el.shadowRoot?.querySelector(".badge")?.className).toContain("tone-success");
    el.remove();
  });
});
