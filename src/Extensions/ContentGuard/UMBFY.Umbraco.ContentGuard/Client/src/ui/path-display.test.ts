import { describe, expect, it } from "vitest";
import { isTechnicalPathLabel, resolveReferenceLabel } from "./path-display.js";
import { UMBFY_BRAND_MARK_SRC, UMBFY_PACKAGE_ICON_SRC } from "./brand-assets.js";

describe("path-display helpers", () => {
  it("rejects raw technical item (0) labels", () => {
    expect(isTechnicalPathLabel("link → item (0)")).toBe(true);
    expect(isTechnicalPathLabel("item (0)")).toBe(true);
    expect(resolveReferenceLabel("link → item (0)")).toBeNull();
  });

  it("keeps friendly multi-value ordinals", () => {
    expect(resolveReferenceLabel("Link 1")).toBe("Link 1");
    expect(resolveReferenceLabel("Link 2")).toBe("Link 2");
    expect(isTechnicalPathLabel("Link 1")).toBe(false);
  });

  it("hides empty single-value reference labels", () => {
    expect(resolveReferenceLabel("")).toBeNull();
    expect(resolveReferenceLabel(null)).toBeNull();
  });
});

describe("brand assets", () => {
  it("uses packaged App_Plugins paths instead of external URLs", () => {
    expect(UMBFY_BRAND_MARK_SRC.startsWith("/App_Plugins/UMBFY.ContentGuard/")).toBe(true);
    expect(UMBFY_PACKAGE_ICON_SRC.startsWith("/App_Plugins/UMBFY.ContentGuard/")).toBe(true);
    expect(UMBFY_BRAND_MARK_SRC).not.toContain("github");
    expect(UMBFY_BRAND_MARK_SRC).not.toContain("http");
  });
});
