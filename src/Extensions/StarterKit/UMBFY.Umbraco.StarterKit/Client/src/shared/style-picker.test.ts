import { describe, expect, it } from "vitest";
import {
  isMissingStyle,
  stylePickerSummary,
  styleRegistryKind,
  themeStyleOptions,
  withInheritOption,
} from "./style-picker.js";

const BUILT_IN = [
  { id: "primary", name: "Primary" },
  { id: "outline", name: "Outline" },
];
const DEFAULT_ID = "umbfy-button-default";

describe("style id picker options (V1 issue #434)", () => {
  it("reads the registry from the data type setting, defaulting to buttons", () => {
    expect(styleRegistryKind("sections")).toBe("sections");
    expect(styleRegistryKind("buttons")).toBe("buttons");
    expect(styleRegistryKind(undefined)).toBe("buttons");
    expect(styleRegistryKind("anything else")).toBe("buttons");
  });

  it("lists the theme's own button styles, marking its Base Button", () => {
    const options = themeStyleOptions(
      "buttons",
      {
        buttonStyles: [
          { id: DEFAULT_ID, name: "Base Button" },
          { id: "umbfy-btn-1", name: "Quote CTA" },
        ],
      },
      BUILT_IN,
      DEFAULT_ID,
    );

    expect(options.map((o) => o.id)).toEqual([DEFAULT_ID, "umbfy-btn-1"]);
    expect(options[0].isDefault).toBe(true);
    expect(options[1].isDefault).toBe(false);
  });

  it("falls back to the built-in button variants when the palette could not be loaded", () => {
    expect(themeStyleOptions("buttons", undefined, BUILT_IN, DEFAULT_ID).map((o) => o.id))
      .toEqual(["primary", "outline"]);
    expect(themeStyleOptions("buttons", { buttonStyles: [] }, BUILT_IN, DEFAULT_ID).map((o) => o.name))
      .toEqual(["Primary", "Outline"]);
  });

  it("lists a theme's bands, with no built-ins to fall back to", () => {
    const options = themeStyleOptions(
      "sections",
      { sectionStyles: [{ id: "umbfy-section-default", name: "Base Content Section", isDefault: true }] },
      BUILT_IN,
      DEFAULT_ID,
    );

    expect(options).toEqual([{ id: "umbfy-section-default", name: "Base Content Section", isDefault: true }]);
    expect(themeStyleOptions("sections", undefined, BUILT_IN, DEFAULT_ID)).toEqual([]);
  });
});

describe("a style the theme no longer defines (V1 issue #434)", () => {
  const options = [{ id: "umbfy-btn-1", name: "Quote CTA" }];

  it("is reported once the options have loaded, and not before", () => {
    expect(isMissingStyle("umbfy-btn-9", options, true)).toBe(true);
    expect(isMissingStyle("umbfy-btn-9", options, false)).toBe(false);
    expect(isMissingStyle("umbfy-btn-1", options, true)).toBe(false);
  });

  it("is never reported for an empty value, which means follow the theme", () => {
    expect(isMissingStyle("", options, true)).toBe(false);
  });

  it("is named in the warning so the editor knows which id is kept", () => {
    expect(stylePickerSummary("preset", "umbfy-btn-9", options)).toBe("Missing style (umbfy-btn-9)");
    expect(stylePickerSummary("inherit", "umbfy-btn-1", options)).toBe("Theme default");
    expect(withInheritOption(options)[0].name).toBe("Theme default");
  });
});
