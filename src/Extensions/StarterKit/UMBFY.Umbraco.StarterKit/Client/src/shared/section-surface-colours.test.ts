import { describe, expect, it } from "vitest";
import { contrastRatio, type DesignPalette } from "../api/design.api.js";
import { resolveSectionSurface, sectionShadeSwatches, sectionSurfaceSelection } from "./section-surface-colours.js";
import { sectionLook } from "./style-library.js";

function palette(background: string): DesignPalette {
  return {
    themeName: "Test", headingFont: "sans", bodyFont: "sans", textPresets: [], buttonStyles: [],
    schemes: [
      { id: "brand", name: "Brand", builtIn: true, background, foreground: "#FFFFFF",
        muted: "#FFFFFF", link: "#FFFFFF", border: "#FFFFFF", hover: background, checks: [] },
    ],
  };
}

describe("section surface swatches", () => {
  it("keeps the previous ids, validates hex and remembers the selected shade's base", () => {
    expect(sectionSurfaceSelection("brand")).toEqual({ base: "brand", step: 500 });
    expect(sectionSurfaceSelection("#abc")).toEqual({ base: "#AABBCC", step: 500 });
    expect(sectionSurfaceSelection("shade:#abc:200")).toEqual({ base: "#AABBCC", step: 200 });
    expect(sectionSurfaceSelection("shade:brand:200")).toEqual({ base: "brand", step: 200 });
    for (const raw of ["#bad; color:red", "shade:brand:123", "shade:bad}:500", "shade:brand:2e2", "shade:brand:200;"]) {
      expect(sectionSurfaceSelection(raw)).toBeUndefined();
    }
  });

  it("uses the existing shade mixer and stores references, not resolved theme colours", () => {
    const shades = sectionShadeSwatches("brand", "#2563EB");
    expect(shades).toHaveLength(11);
    expect(shades.find((s) => s.label === "500")?.value).toBe("brand");
    expect(shades.find((s) => s.label === "200")).toMatchObject({ value: "shade:brand:200", background: "#BED0F9" });
    expect(shades.find((s) => s.label === "700")?.background).toBe("#1A45A5");
  });

  it("updates a theme shade on palette changes and preserves a custom shade", () => {
    const original = palette("#2563EB");
    const changed = palette("#0D9488");
    expect(resolveSectionSurface("shade:brand:200", original)?.background).toBe("#BED0F9");
    expect(resolveSectionSurface("shade:brand:200", changed)?.background).not.toBe("#BED0F9");
    expect(resolveSectionSurface("shade:#2563EB:200", original)?.background).toBe(
      resolveSectionSurface("shade:#2563EB:200", changed)?.background);
    expect(resolveSectionSurface("shade:missing:200", changed)).toBeUndefined();
  });

  it("draws a readable live section for light and dark backgrounds and respects explicit text overrides", () => {
    for (const scheme of ["#F0F0F0", "#101020", "shade:brand:200", "shade:brand:900", "#777777"]) {
      const look = sectionLook({ scheme }, {}, palette("#2563EB"));
      expect(contrastRatio(look.text, look.background)).toBeGreaterThanOrEqual(4.5);
      expect(contrastRatio(look.muted, look.background)).toBeGreaterThanOrEqual(4.5);
    }
    const override = sectionLook({ scheme: "#FFFFFF", textColor: "#123456" }, {}, palette("#2563EB"));
    expect(override.text).toBe("#123456");
    const inherited = sectionLook({}, { scheme: "shade:brand:200" }, palette("#2563EB"));
    expect(inherited.background).toBe("#BED0F9");
    const gradient = sectionLook({ gradientFrom: "#102030", gradientTo: "shade:brand:900" }, {}, palette("#2563EB"));
    expect(gradient.background).toMatch(/^linear-gradient\(135deg,#102030,#/);
    expect(gradient.text).toBe("#FFFFFF");
  });
});
