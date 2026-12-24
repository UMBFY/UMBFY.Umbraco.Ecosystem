import { describe, expect, it } from "vitest";
import { asHex, mix, themeSwatches } from "./theme-swatches.js";

describe("theme swatches", () => {
  it("offers the draft's own colours, each once, in field order", () => {
    const { colours } = themeSwatches({ colorPrimary: "#1D4ED8", colorSecondary: "#334155", colorHeading: "#1d4ed8", colorBackground: "warm" });
    expect(colours).toEqual([
      { value: "#1d4ed8", label: "Primary" },
      { value: "#334155", label: "Secondary" },
      { value: "#fdf8f3", label: "Background" },
    ]);
  });

  it("follows a palette pick: new primary, new choices", () => {
    expect(themeSwatches({ colorPrimary: "#0f766e" }).colours[0].value).toBe("#0f766e");
    expect(themeSwatches({ colorPrimary: "#1d4ed8" }).colours[0].value).toBe("#1d4ed8");
  });

  it("adds lighter and darker variations of the brand colours", () => {
    const { variations } = themeSwatches({ colorPrimary: "#808080" });
    expect(variations.map((v) => v.label)).toEqual(["Primary, lightest", "Primary, lighter", "Primary, light", "Primary, dark"]);
    expect(variations.map((v) => v.value)).toEqual(["#f2f2f2", "#d9d9d9", "#b3b3b3", "#5a5a5a"]);
    expect(themeSwatches({ colorPrimary: "#000000" }).variations.map((v) => v.label)).not.toContain("Primary, dark");
    expect(mix("#ffffff", -0.3)).toBe("#b3b3b3");
  });

  it("is empty without colours, so the field falls back to the saved theme", () => {
    expect(themeSwatches({})).toEqual({ colours: [], variations: [] });
    expect(asHex("not a colour")).toBeUndefined();
    expect(asHex("#abc")).toBe("#aabbcc");
  });
});
