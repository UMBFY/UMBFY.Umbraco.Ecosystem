import { describe, expect, it } from "vitest";
import { nextPaletteId, paletteChecks, paletteSwatches, readPaletteValue, writePaletteValue } from "./palette-library.js";

describe("palette library value", () => {
  it("reads a bare id as before and writes one back while there are no own palettes", () => {
    expect(readPaletteValue("forest")).toEqual({ selected: "forest", custom: [] });
    expect(readPaletteValue(undefined)).toEqual({ selected: "", custom: [] });
    expect(writePaletteValue({ selected: "forest", custom: [] })).toBe("forest");
  });

  it("round-trips own palettes", () => {
    const value = { selected: "custom-1", custom: [{ id: "custom-1", name: "Brand", values: { colorPrimary: "#dc7979", colorBackground: "warm" } }] };
    expect(readPaletteValue(writePaletteValue(value))).toEqual(value);
  });

  it("keeps only real colours, so nothing else reaches a style attribute", () => {
    const raw = JSON.stringify({
      selected: "x",
      custom: [
        { id: "custom-1", name: "Bad", values: { colorPrimary: "red;background:url(javascript:alert(1))" } },
        { id: "custom-2", name: " Good ", values: { colorPrimary: "#ABC", colorText: "url(x)", colorBackground: "warm", other: "#fff" } },
        { id: "../x", name: "Bad id", values: { colorPrimary: "#123456" } },
      ],
    });
    expect(readPaletteValue(raw).custom).toEqual([{ id: "custom-2", name: "Good", values: { colorPrimary: "#abc", colorBackground: "warm" } }]);
    expect(readPaletteValue("{not json").custom).toEqual([]);
  });

  it("never reuses an id", () => {
    expect(nextPaletteId([])).toBe("custom-1");
    expect(nextPaletteId([{ id: "custom-3", name: "a", values: {} }, { id: "custom-1", name: "b", values: {} }])).toBe("custom-4");
  });

  it("checks contrast like the built-in palettes are checked", () => {
    const checks = paletteChecks({ colorPrimary: "#ffe066", colorText: "#222222", colorBackground: "white" });
    expect(checks.find((c) => c.label === "Text on background")?.pass).toBe(true);
    expect(checks.find((c) => c.label === "Button label on primary")?.pass).toBe(false);
  });

  it("offers each palette colour once, after the theme's own", () => {
    const custom = [
      { id: "custom-1", name: "A", values: { colorPrimary: "#111111", colorSecondary: "#222222" } },
      { id: "custom-2", name: "B", values: { colorPrimary: "#222222", colorAccent: "#333333" } },
    ];
    expect(paletteSwatches(custom, new Set(["#111111"])).map((s) => s.value)).toEqual(["#222222", "#333333"]);
  });
});
