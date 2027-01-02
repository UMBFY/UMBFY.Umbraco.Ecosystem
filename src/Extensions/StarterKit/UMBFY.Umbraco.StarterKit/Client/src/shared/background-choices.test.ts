import { describe, expect, it } from "vitest";
import { BACKGROUND_KINDS, backgroundKindChoices, GRADIENT_DIRECTIONS, CTA_BANNER_CONTENT_TYPE_KEY, HERO_CONTENT_TYPE_KEY, inheritDetail, NEWSLETTER_CONTENT_TYPE_KEY, OVERLAY_STOPS, imageReadability, showsContentOverlay } from "./background-choices.js";
import { contrastRatio } from "../api/design.api.js";
import { headingLooks, headingOwnedSettings, TEXT_PRESETS } from "./typography.js";

describe("background choices (0.77)", () => {
  it("offers every kind the renderer knows, as tiles", () => {
    expect(BACKGROUND_KINDS.map((k) => k.value)).toEqual(["media", "video"]);
    // An older kind still shows on a block that uses it, and only there.
    expect(backgroundKindChoices("gradient").map((k) => k.value)).toEqual(["media", "video", "gradient"]);
    expect(backgroundKindChoices("scheme").map((k) => k.value)).toEqual(["media", "video", "scheme"]);
    expect(backgroundKindChoices("inherit").map((k) => k.value)).toEqual(["media", "video"]);
    expect(GRADIENT_DIRECTIONS.map((d) => d.angle)).toEqual([0, 45, 90, 135, 180, 225, 270, 315]);
    // 135° is the default direction and must be one of the arrows.
    expect(GRADIENT_DIRECTIONS.some((d) => d.angle === 135)).toBe(true);
    expect(OVERLAY_STOPS.every((s) => s.value >= 0 && s.value <= 0.95)).toBe(true);
  });

  it("shows the content-media overlay on a Hero, or wherever a value uses it", () => {
    expect(showsContentOverlay({ schemaVersion: "1", kind: "inherit" }, HERO_CONTENT_TYPE_KEY.toUpperCase())).toBe(true);
    expect(showsContentOverlay({ schemaVersion: "1", kind: "inherit" }, "other")).toBe(false);
    expect(showsContentOverlay({ schemaVersion: "1", kind: "inherit" }, undefined)).toBe(false);
    expect(showsContentOverlay({ schemaVersion: "1", kind: "scheme", schemeId: "brand" }, "other")).toBe(false);
    expect(showsContentOverlay({ schemaVersion: "1", kind: "scheme", overlayOpacity: 0.5 }, "other")).toBe(true);
    expect(showsContentOverlay({ schemaVersion: "1", kind: "inherit", schemeId: "dark" }, "other")).toBe(true);
    // An image background has its own overlay.
    expect(showsContentOverlay({ schemaVersion: "1", kind: "media", overlayOpacity: 0.6 }, HERO_CONTENT_TYPE_KEY)).toBe(false);
  });
});

describe("heading style vs the Heading editor (0.77)", () => {
  it("lists what the Heading editor owns, so it can be cleared", () => {
    expect(headingOwnedSettings({ schemaVersion: "1", mode: "preset", roleId: "type.h2" })).toEqual([]);
    expect(headingOwnedSettings({ schemaVersion: "1", mode: "preset", element: "h3", alignment: "center", weight: "bold" }).map((o) => o.key))
      .toEqual(["element", "alignment", "weight"]);
  });

  it("offers heading sizes, plus the current look when it is another", () => {
    expect(headingLooks(TEXT_PRESETS, undefined).map((p) => p.group)).toEqual(["Display", "Display", "Display", "Heading", "Heading", "Heading", "Heading"]);
    expect(headingLooks(TEXT_PRESETS, "type.body").some((p) => p.roleId === "type.body")).toBe(true);
  });
});


describe("text on an image (0.105)", () => {
  it("passes light text through a strong dark overlay on any photo", () => {
    expect(imageReadability("#ffffff", "#000000", 0.6, contrastRatio).pass).toBe(true);
  });

  it("fails a weak overlay and names the strength that fixes it", () => {
    const check = imageReadability("#ffffff", "#000000", 0.2, contrastRatio);
    expect(check.pass).toBe(false);
    expect(check.needed).toBeGreaterThan(0.2);
    expect(imageReadability("#ffffff", "#000000", check.needed!, contrastRatio).pass).toBe(true);
  });

  it("checks dark text against black, the worst photo for it", () => {
    expect(imageReadability("#111111", "#ffffff", 0, contrastRatio).pass).toBe(false);
    expect(imageReadability("#111111", "#ffffff", 0.8, contrastRatio).pass).toBe(true);
  });

  it("knows when no strength can help: text the colour of its overlay", () => {
    expect(imageReadability("#ffffff", "#f8f8f8", 0, contrastRatio).needed).toBeUndefined();
  });
});

describe("inheritDetail", () => {
  it("says what Theme shows for blocks with a brand band of their own", () => {
    expect(inheritDetail(CTA_BANNER_CONTENT_TYPE_KEY)).toContain("Brand colour");
    expect(inheritDetail(NEWSLETTER_CONTENT_TYPE_KEY.toUpperCase())).toContain("Banner: brand colour");
    expect(inheritDetail("a1000001-0006-4000-8000-000000000001")).toBe("Page background");
    expect(inheritDetail(undefined)).toBe("Page background");
  });
});
