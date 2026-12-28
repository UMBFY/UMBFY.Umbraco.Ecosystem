import { describe, expect, it } from "vitest";
import { matchesPalette, SWATCH_ALIASES } from "./colour-palette-picker.element.js";

const ocean = {
  id: "ocean",
  name: "Ocean",
  mood: "Calm",
  values: { colorPrimary: "#0369A1", colorBackground: "#FFFFFF", colorDark: "#0C2A3F" },
};

describe("colour palette picker", () => {
  it("knows the colours still are the palette's, whatever the letter case", () => {
    expect(matchesPalette(ocean, { colorPrimary: "#0369a1", colorBackground: "#ffffff", colorDark: "#0C2A3F" })).toBe(true);
  });

  it("knows an editor has changed a colour since", () => {
    expect(matchesPalette(ocean, { colorPrimary: "#ff0000", colorBackground: "#FFFFFF", colorDark: "#0C2A3F" })).toBe(false);
  });

  it("does not take an empty field for the palette's colour", () => {
    expect(matchesPalette(ocean, { colorPrimary: "#0369A1", colorBackground: "#FFFFFF" })).toBe(false);
    expect(matchesPalette(ocean, {})).toBe(false);
  });

  it("draws brand, second, highlight, page and dark colours", () => {
    expect([...SWATCH_ALIASES]).toEqual(["colorPrimary", "colorSecondary", "colorAccent", "colorBackground", "colorDark"]);
  });
});
