import { describe, expect, it } from "vitest";
import type { DesignPalette } from "../api/design.api.js";
import { readLibraryConfig, typeLook } from "./style-library.js";

const palette = {
  themeName: "T",
  schemes: [{ id: "page", background: "#ffffff", foreground: "#111111" }, { id: "primary", background: "#2563eb", foreground: "#2563eb" }],
  buttonStyles: [],
  textPresets: [],
  headingFont: "Lora, serif",
  bodyFont: "Inter, sans-serif",
  fonts: [{ id: "umbfy-font-a", name: "Display", stack: "'Display', serif", style: "normal", weight: 700 }],
} as unknown as DesignPalette;

describe("heading styles preview", () => {
  it("follows the theme's scale where the role sets nothing, as the server builds it", () => {
    const h1 = typeLook("h1", {}, { scale: ["balanced"] }, 16, palette, "Headings");
    expect(h1.sizes.desktop).toBe(39); // 16 × 1.25⁴ = 39.06, under the 52px cap
    expect(h1.sizes.mobile).toBe(27); // × 0.68
    expect(h1.weight).toBe(700);
    expect(h1.family).toBe("Lora, serif");
    expect(h1.colour).toBe("#111111");
    expect(typeLook("display-xl", {}, { scale: "dramatic" }, 16, palette, "Display").sizes.desktop).toBe(88); // 16 × 1.333⁶ ≈ 90, capped at 5.5rem
    expect(typeLook("body", {}, {}, 18, palette, "Body text").family).toBe("Inter, sans-serif");
  });

  it("takes the role's own settings over the base, including choices stored as arrays", () => {
    const h2 = typeLook(
      "h2",
      { font: "umbfy-font-a", color: "primary", weight: ["800"], transform: "uppercase", lineHeight: "110", tracking: "1", sizeDesktop: "44" },
      { headingWeight: "600", uppercase: false },
      16,
      palette,
      "Headings",
    );
    expect(h2).toMatchObject({ family: "'Display', serif", colour: "#2563eb", weight: 800, transform: "uppercase", lineHeight: 1.1, tracking: "1px" });
    expect(h2.sizes.desktop).toBe(44);
    expect(h2.sizes.wide).toBe(44);
    expect(h2.own).toEqual({ mobile: false, tablet: false, desktop: true, wide: false });
  });

  it("applies the base heading's weight and case to headings only, and never colours body text", () => {
    const base = { headingWeight: 600, uppercase: true, headingTracking: "wide" };
    expect(typeLook("h3", {}, base, 16, palette, "Headings")).toMatchObject({ weight: 600, transform: "uppercase", tracking: "0.02em" });
    expect(typeLook("body", { color: "primary" }, base, 16, palette, "Body text")).toMatchObject({ weight: 400, transform: "none", colour: "#111111" });
  });

  it("reads the role list from the library configuration", () => {
    const config = readLibraryConfig(
      JSON.stringify({ kind: "headings", collectionAlias: "c", elementTypeKey: "k", groups: [], fields: [], roles: [{ id: "h1", label: "Heading 1", group: "Headings" }, { id: 3 }] }),
    );
    expect(config?.roles).toEqual([{ id: "h1", label: "Heading 1", group: "Headings" }]);
  });
});
