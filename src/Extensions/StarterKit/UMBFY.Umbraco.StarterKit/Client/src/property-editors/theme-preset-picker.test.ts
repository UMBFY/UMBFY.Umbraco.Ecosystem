import { describe, expect, it } from "vitest";
import { presetEntries } from "./theme-preset-picker.element.js";
import type { ThemeDesignerPreset } from "../api/theme-designer.api.js";

const preset = (values?: ThemeDesignerPreset["values"]): ThemeDesignerPreset =>
  ({ id: "corporate", name: "Corporate", description: "", recipe: {}, values }) as ThemeDesignerPreset;

describe("theme preset picker", () => {
  it("writes the preset's native values, and leaves Based on to its own property", () => {
    const entries = presetEntries(preset({ basedOn: "corporate", colorPrimary: "#112233", typeScale: "tight" }));

    expect(entries).toEqual([
      ["colorPrimary", "#112233"],
      ["typeScale", "tight"],
    ]);
  });

  it("writes a dropdown's pick as the array its editor keeps, and null to clear a field", () => {
    const entries = presetEntries(preset({ shapeCorners: ["rounded"], spacingSection: null }));

    expect(entries).toEqual([
      ["shapeCorners", ["rounded"]],
      ["spacingSection", null],
    ]);
  });

  it("writes nothing when the server sent no values", () => {
    expect(presetEntries(preset())).toEqual([]);
  });
});
