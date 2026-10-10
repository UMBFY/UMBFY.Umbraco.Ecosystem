import { describe, expect, it } from "vitest";
import { applyPreset, DEFAULT_RECIPE, extractPalette, FONT_PAIRINGS, isLocked, normalizeHex, previewUrl, toRecipe } from "./theme-designer.js";

describe("theme designer helpers", () => {
  it("merges stored values over the defaults, section by section", () => {
    expect(toRecipe(null)).toEqual(DEFAULT_RECIPE);
    expect(toRecipe("not json")).toEqual(DEFAULT_RECIPE);
    const recipe = toRecipe(JSON.stringify({ colors: { primary: "#FF0000" }, type: { baseSize: 18 } }));
    expect(recipe.colors).toEqual({ primary: "#FF0000", background: "white" });
    expect(recipe.type.baseSize).toBe(18);
    expect(recipe.type.scale).toBe("balanced");
    expect(recipe.fonts.heading.id).toBe("system:sans");
  });

  it("applies a preset but keeps the locks and drops overrides", () => {
    const current = toRecipe({ locks: ["colors"], overrides: { "color.status.error": "#B91C1C" } });
    const next = applyPreset(current, toRecipe({ colors: { primary: "#111111" } }), "umbfy.preset.bold");
    expect(next.colors.primary).toBe("#111111");
    expect(next.basedOn).toBe("umbfy.preset.bold");
    expect(next.locks).toEqual(["colors"]);
    expect(next.overrides).toBeNull();
  });

  it("only locks panels for people who cannot manage locks", () => {
    const recipe = toRecipe({ locks: ["fonts"] });
    expect(isLocked(recipe, "fonts", false)).toBe(true);
    expect(isLocked(recipe, "fonts", true)).toBe(false);
    expect(isLocked(recipe, "colors", false)).toBe(false);
  });

  it("normalises hex colours", () => {
    expect(normalizeHex("#abc")).toBe("#AABBCC");
    expect(normalizeHex("12ab34")).toBe("#12AB34");
    expect(normalizeHex("#12ab34ff")).toBe("#12AB34");
    expect(normalizeHex("red")).toBeNull();
    expect(normalizeHex("")).toBeNull();
  });

  it("adds or replaces the preview token", () => {
    expect(previewUrl("https://site.test/about/?a=1", "umbfyThemePreview", "abc")).toBe(
      "https://site.test/about/?a=1&umbfyThemePreview=abc",
    );
    expect(previewUrl("https://site.test/?umbfyThemePreview=old", "umbfyThemePreview", "new")).toBe(
      "https://site.test/?umbfyThemePreview=new",
    );
  });

  it("picks brand colours from a logo and ignores white, black, grey and transparent pixels", () => {
    const px = (r: number, g: number, b: number, a = 255, n = 1) => Array.from({ length: n }, () => [r, g, b, a]).flat();
    const data = [
      ...px(255, 255, 255, 255, 50),
      ...px(0, 0, 0, 255, 50),
      ...px(128, 128, 128, 255, 50),
      ...px(10, 200, 10, 0, 50),
      ...px(37, 99, 235, 255, 20),
      ...px(234, 88, 12, 255, 10),
    ];
    expect(extractPalette(data)).toEqual(["#2563EB", "#EA580C"]);
  });

  it("ships unique font pairings", () => {
    expect(new Set(FONT_PAIRINGS.map((p) => p.name)).size).toBe(FONT_PAIRINGS.length);
  });
});
