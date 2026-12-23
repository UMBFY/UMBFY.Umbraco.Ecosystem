import { describe, expect, it } from "vitest";
import { FONT_SETS, matchingSet } from "./font-set-picker.element.js";
import { providersFor } from "./font-picker.element.js";

describe("font sets", () => {
  it("have unique ids and name catalogue-shaped fonts", () => {
    expect(new Set(FONT_SETS.map((s) => s.id)).size).toBe(FONT_SETS.length);
    for (const set of FONT_SETS) {
      expect(set.heading).toMatch(/^(google|system):[a-z0-9-]+$/);
      expect(set.body).toMatch(/^(google|system):[a-z0-9-]+$/);
    }
  });

  it("include one that downloads nothing", () => {
    expect(FONT_SETS.some((s) => s.heading.startsWith("system:") && s.body.startsWith("system:"))).toBe(true);
  });

  it("are matched by the two fonts the fields hold", () => {
    expect(matchingSet("google:space-grotesk", "google:inter")?.id).toBe("modern");
    expect(matchingSet("google:inter", "google:space-grotesk")).toBeUndefined();
  });
});

describe("font sources", () => {
  it("offer one way to add an own font: Your fonts", () => {
    const labels = providersFor("google:inter").map((p) => p.label);
    expect(labels).toContain("Your fonts");
    expect(labels).not.toContain("Own font (earlier)");
  });

  it("keep the earlier own-font source for a theme that still uses it", () => {
    expect(providersFor("custom").map((p) => p.value)).toContain("custom");
  });
});
