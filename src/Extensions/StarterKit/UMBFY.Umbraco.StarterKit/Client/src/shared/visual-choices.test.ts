import { describe, expect, it } from "vitest";
import {
  ASPECT_RATIOS,
  CARD_TYPES,
  CARD_WIDTHS,
  GRID_COLUMNS,
  IMAGE_POSITIONS,
  selectedVisual,
  visualChoiceSet,
  visualOptions,
} from "./visual-choices.js";
import { readColumns } from "../property-editors/columns-picker.element.js";
import { designVisual } from "./design-visuals.js";
import { COMPONENT_CHOICES, ITEM_LOOKS, ITEM_OPTIONS, itemDefault, matchStyleLook } from "./component-design.js";

const CARD_TYPE_ITEMS = ["standard", "icon", "image", "background-image", "featured", "horizontal", "minimal"];

describe("visual choices (0.76)", () => {
  it("picks the picture set from the data type's setting, else from its items", () => {
    expect(visualChoiceSet("card-type", [])).toBe(CARD_TYPES);
    expect(visualChoiceSet(undefined, CARD_TYPE_ITEMS)).toBe(CARD_TYPES);
    expect(visualChoiceSet(undefined, ["top", "start", "end", "background"])).toBe(IMAGE_POSITIONS);
    expect(visualChoiceSet(undefined, ["auto", "16-9", "4-3", "3-2", "1-1", "3-4", "21-9"])).toBe(ASPECT_RATIOS);
    expect(visualChoiceSet(undefined, ["1", "2", "3"])).toBe(CARD_WIDTHS);
    expect(visualChoiceSet(undefined, ["a", "b"])).toBeUndefined();
  });

  it("draws every card type and keeps the data type's order and extra values", () => {
    expect(visualOptions(CARD_TYPES, CARD_TYPE_ITEMS).map((o) => o.value)).toEqual(CARD_TYPE_ITEMS);
    expect(visualOptions(CARD_TYPES, CARD_TYPE_ITEMS).every((o) => o.visual)).toBe(true);
    // A value a site added keeps a (plain) tile; values meaning Default are folded into the Default tile.
    expect(visualOptions(CARD_TYPES, [...CARD_TYPE_ITEMS, "custom"]).at(-1)).toEqual({ value: "custom", label: "custom" });
    expect(visualOptions(ASPECT_RATIOS, ["auto", "16-9"]).map((o) => o.value)).toEqual(["16-9"]);
    expect(visualOptions(undefined, ["x"])).toEqual([{ value: "x", label: "x" }]);
  });

  it("shows stored defaults (auto, one column) as the Default tile", () => {
    expect(selectedVisual(ASPECT_RATIOS, "auto")).toBeNull();
    expect(selectedVisual(CARD_WIDTHS, "1")).toBeNull();
    expect(selectedVisual(CARD_WIDTHS, "2")).toBe("2");
    expect(selectedVisual(CARD_TYPES, undefined)).toBeNull();
  });

  it("reads grid columns as a whole number", () => {
    expect(readColumns(3)).toBe(3);
    expect(readColumns("4")).toBe(4);
    expect(readColumns("")).toBeUndefined();
    expect(readColumns("2.5")).toBeUndefined();
    expect(GRID_COLUMNS.options.map((o) => o.value)).toEqual(["1", "2", "3", "4", "5", "6"]);
  });
});

describe("item design (0.76)", () => {
  it("draws corners, shadow, border, panel, padding and hover — nothing else", () => {
    for (const option of ITEM_OPTIONS) {
      expect(designVisual(option, null)).toBeDefined();
      for (const [value] of COMPONENT_CHOICES[option]) expect(designVisual(option, value)).toBeDefined();
    }
    expect(designVisual("animation", "fade")).toBeUndefined();
  });

  it("offers looks that only use known choices and says what Default keeps", () => {
    for (const look of ITEM_LOOKS) {
      for (const [option, value] of Object.entries(look.values)) {
        if (value !== null) expect(COMPONENT_CHOICES[option].some(([v]) => v === value)).toBe(true);
      }
    }
    expect(matchStyleLook({}, ITEM_LOOKS)).toBe("theme");
    expect(matchStyleLook({ preset: "elevated", radius: "medium", shadow: "elevated" }, ITEM_LOOKS)).toBe("elevated");
    expect(itemDefault("preset")).toBe("Theme card");
    expect(itemDefault("radius")).toBe("From the theme");
  });
});
