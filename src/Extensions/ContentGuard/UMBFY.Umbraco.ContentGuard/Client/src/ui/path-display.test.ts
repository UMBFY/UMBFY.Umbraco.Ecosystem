import { describe, expect, it } from "vitest";
import { isTechnicalPathLabel, resolveReferenceLabel } from "./path-display.js";
import {
  UMBFY_BRAND_MARK_SRC,
  UMBFY_LOGO_SRC,
  UMBFY_PACKAGE_ICON_SRC,
} from "./brand-assets.js";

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
  it("uses packaged UMBFY logo for primary branding", () => {
    expect(UMBFY_LOGO_SRC).toBe(
      "/App_Plugins/UMBFY.ContentGuard/assets/umbfy-logo.png",
    );
    expect(UMBFY_BRAND_MARK_SRC).toBe(UMBFY_LOGO_SRC);
    expect(UMBFY_BRAND_MARK_SRC).not.toContain("umbfy-content-guard-icon");
    expect(UMBFY_BRAND_MARK_SRC).not.toContain("umbfy-mark.png");
  });

  it("keeps package icon as a separate non-header asset", () => {
    expect(UMBFY_PACKAGE_ICON_SRC).toBe(
      "/App_Plugins/UMBFY.ContentGuard/assets/umbfy-content-guard-icon.png",
    );
    expect(UMBFY_PACKAGE_ICON_SRC).not.toBe(UMBFY_BRAND_MARK_SRC);
  });

  it("never uses remote avatar URLs at runtime", () => {
    for (const src of [UMBFY_LOGO_SRC, UMBFY_BRAND_MARK_SRC, UMBFY_PACKAGE_ICON_SRC]) {
      expect(src.startsWith("/App_Plugins/UMBFY.ContentGuard/")).toBe(true);
      expect(src).not.toContain("github");
      expect(src).not.toContain("avatars.githubusercontent.com");
      expect(src).not.toContain("http");
    }
  });
});
