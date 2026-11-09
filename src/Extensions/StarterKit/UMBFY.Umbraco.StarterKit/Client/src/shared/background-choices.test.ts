import { describe, expect, it } from "vitest";
import { BACKGROUND_KINDS, GRADIENT_DIRECTIONS, HERO_CONTENT_TYPE_KEY, OVERLAY_STOPS, showsContentOverlay } from "./background-choices.js";
import { headingLooks, headingOwnedSettings, TEXT_PRESETS } from "./typography.js";

describe("background choices (0.77)", () => {
  it("offers every kind the renderer knows, as tiles", () => {
    expect(BACKGROUND_KINDS.map((k) => k.value)).toEqual(["scheme", "gradient", "media", "transparent", "custom"]);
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
