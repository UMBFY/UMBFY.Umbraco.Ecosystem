import { describe, expect, it } from "vitest";
import { render } from "@umbraco-cms/backoffice/external/lit";
import {
  ASPECT_RATIOS,
  CARD_TYPES,
  CARD_WIDTHS,
  COLUMN_RATIOS,
  CONTACT_FORM_STYLES,
  FOOTER_COLUMN_WIDTHS,
  FOOTER_PHONE_LAYOUTS,
  GRID_COLUMNS,
  HEADER_EDGES,
  HEADER_HEIGHTS,
  HEADER_SHAPES,
  IMAGE_POSITIONS,
  ITEM_ALIGNMENTS,
  MEDIA_WIDTHS,
  NEWSLETTER_STYLES,
  VISUAL_CHOICE_SETS,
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

describe("section and builder settings (0.77)", () => {
  // The items each data type stores (server: StarterKitComponentSchemaInstaller / FooterBuilderChoices / HeaderBuilderChoices).
  const sets: Array<[string, string[]]> = [
    ["column-ratio", ["50-50", "33-67", "67-33", "25-75", "75-25"]],
    ["media-width", ["narrow", "default", "wide", "full"]],
    ["footer-columns", ["equal", "wide-first", "wide-middle", "wide-last"]],
    ["footer-phone", ["stack", "two", "center"]],
    ["item-align", ["start", "center", "end"]],
    ["header-shape", ["standard", "floating"]],
    ["header-height", ["standard", "compact", "tall"]],
    ["header-edge", ["none", "line", "shadow"]],
    ["contact-form", ["stacked", "split", "card"]],
    ["newsletter", ["stacked", "inline", "card", "banner"]],
  ];

  it("draws every stored value; the value the renderer falls back to is the Default tile", () => {
    for (const [id, items] of sets) {
      const set = visualChoiceSet(id, items)!;
      expect(set, id).toBe(VISUAL_CHOICE_SETS[id]);
      const tiles = visualOptions(set, items);
      // Every value but the Default one has its own drawn tile, and nothing unknown is added.
      expect(tiles.every((o) => o.visual), id).toBe(true);
      expect([...set.defaultValues!, ...tiles.map((o) => o.value)].sort(), id).toEqual([...items].sort());
      expect(selectedVisual(set, set.defaultValues![0]), id).toBeNull();
      expect(set.inherit.visual, id).toBeDefined();
    }
  });

  it("keeps the renderers' fallbacks as Default", () => {
    expect(COLUMN_RATIOS.defaultValues).toEqual(["50-50"]);
    expect(MEDIA_WIDTHS.defaultValues).toEqual(["default"]);
    expect(FOOTER_COLUMN_WIDTHS.defaultValues).toEqual(["equal"]);
    expect(FOOTER_PHONE_LAYOUTS.defaultValues).toEqual(["stack"]);
    expect(ITEM_ALIGNMENTS.defaultValues).toEqual(["start"]);
    expect(HEADER_SHAPES.defaultValues).toEqual(["standard"]);
    expect(HEADER_HEIGHTS.defaultValues).toEqual(["standard"]);
    expect(HEADER_EDGES.defaultValues).toEqual(["none"]);
    expect(CONTACT_FORM_STYLES.defaultValues).toEqual(["stacked"]);
    expect(NEWSLETTER_STYLES.defaultValues).toEqual(["stacked"]);
    expect(CONTACT_FORM_STYLES.inherit.detail).toBe("Stacked");
  });
});

describe("logo cloud choices (0.89)", () => {
  it("draws colour and size, with Greyscale and Medium as the Default tile", () => {
    const colour = visualChoiceSet("logo-colour", ["greyscale", "colour", "mono"]);
    expect(colour?.inherit.label).toBe("Default");
    expect(visualOptions(colour, ["greyscale", "colour", "mono"]).map((o) => o.label)).toEqual(["Full colour", "One colour"]);
    const size = visualChoiceSet("logo-size", ["small", "medium", "large"]);
    expect(visualOptions(size, ["small", "medium", "large"]).map((o) => o.value)).toEqual(["small", "large"]);
  });
});

describe("theme design language (V1 issue #434)", () => {
  const sets = [
    "section-space",
    "section-gap",
    "section-corners",
    "section-shadow",
    "border-width",
    "eyebrow-position",
    "eyebrow-rule",
    "button-kind",
    "button-corners",
    "button-padding",
    "button-mobile-width",
    "theme-corners",
    "element-corners",
    "input-corners",
    "menu-corners",
    "shadow-strength",
    "shadow-preset",
    "body-weight",
    "text-weight",
    "text-case",
    "link-underline",
    "spacing-scale",
    "theme-section-space",
    "mobile-space",
    "card-space",
    "rhythm",
    "paragraph-space",
    "gutters",
    "grid-gap",
    "list-indent",
    "list-item-space",
    "heading-align",
    "font-hosting",
    "gradient-type",
    "type-scale",
    "line-height",
    "heading-tracking",
    "body-tracking",
    "button-tracking",
    "content-width",
    "section-measure",
    "density",
    "breakpoints",
    "theme-logo-size",
    "motion-speed",
    "motion-easing",
    "hover-lift",
    "dark-mode",
    "button-icon-size",
    "button-icon-gap",
    "button-hover-effect",
    "button-font",
  ];

  it("has a picture set for every theme drop-down that is drawn", () => {
    for (const id of sets) {
      const set = visualChoiceSet(id, []);
      expect(set, id).toBeDefined();
      expect(set!.options.length, id).toBeGreaterThan(1);
      for (const option of set!.options) {
        expect(option.visual, `${id}/${option.value}`).toBeDefined();
      }
    }
  });

  /**
   * A theme field empty means "follow the theme", never a value: none of these sets may fold a stored value into
   * the Default tile, or an editor who picked None would see Default and the compiler would be told nothing.
   */
  it("keeps Default meaning empty, so no stored value is folded into it", () => {
    for (const id of sets) {
      const set = visualChoiceSet(id, [])!;
      expect(set.defaultValues ?? [], id).toEqual([]);
      expect(set.inherit.label, id).toBe("Default");
    }
  });

  it("offers every value the data type allows, in the set's order", () => {
    expect(visualOptions(visualChoiceSet("button-kind", []), ["solid", "outline", "ghost", "link"]).map((o) => o.value))
      .toEqual(["solid", "outline", "ghost", "link"]);
    expect(visualOptions(visualChoiceSet("section-space", []), ["none", "compact", "comfortable", "spacious", "extra"]).map((o) => o.value))
      .toEqual(["none", "compact", "comfortable", "spacious", "extra"]);
    expect(visualOptions(visualChoiceSet("eyebrow-rule", []), ["none", "above", "below"]).map((o) => o.label))
      .toEqual(["None", "Above", "Below"]);
  });

  /**
   * The corner, shadow and spacing families are built from shared step lists, so this is where their full value
   * lists are held in step with the theme's drop-downs: the C# guard can only see the values a set writes out.
   */
  it("draws exactly the corners each drop-down allows", () => {
    expect(visualChoiceSet("theme-corners", [])!.options.map((o) => o.value))
      .toEqual(["sharp", "subtle", "soft", "rounded", "extra", "pill"]);
    expect(visualChoiceSet("element-corners", [])!.options.map((o) => o.value))
      .toEqual(["sharp", "subtle", "soft", "rounded", "extra", "pill", "leaf"]);
    expect(visualChoiceSet("input-corners", [])!.options.map((o) => o.value))
      .toEqual(["sharp", "subtle", "soft", "rounded", "pill"]);
    expect(visualChoiceSet("menu-corners", [])!.options.map((o) => o.value))
      .toEqual(["sharp", "subtle", "soft", "rounded", "extra"]);
  });

  /**
   * The last four plain drop-downs in the package. Each set keeps the data type's own values, so an existing
   * site's stored value still resolves, and names the value the renderer falls back to on the Default tile.
   */
  it("draws the four settings that used to be bare drop-downs", () => {
    const cases: [string, string[], string, string][] = [
      ["spacer-size", ["small", "medium", "large", "extra-large"], "medium", "Medium"],
      ["newsletter-names", ["No name", "First name", "First and last name"], "No name", "E-mail only"],
      ["mega-columns", ["Automatic", "2 columns", "3 columns", "4 columns"], "Automatic", "Automatic"],
      ["mega-width", ["Aligned to the page", "Full width"], "Aligned to the page", "Aligned to the page"],
    ];
    for (const [id, values, fallback, detail] of cases) {
      const set = visualChoiceSet(id, []);
      expect(set, id).toBeTruthy();
      // The value the renderer falls back to is the Default tile, so it is not repeated among the options.
      expect(set!.defaultValues, id).toEqual([fallback]);
      expect(set!.inherit.detail, id).toBe(detail);
      expect(visualOptions(set, values).map((o) => o.value), id).toEqual(values.filter((v) => v !== fallback));
    }
  });

  /**
   * Every set is drawn, not described, so each drawing has to survive a real render: a thrown template would
   * otherwise only show up in the backoffice.
   */
  it("draws every set without throwing, and every tile carries a picture", () => {
    for (const set of Object.values(VISUAL_CHOICE_SETS)) {
      const host = document.createElement("div");
      document.body.append(host);
      const tiles = [set.inherit, ...set.options];
      for (const tile of tiles) {
        render(tile.visual, host);
        expect(host.querySelector("svg"), `${set.id}: ${"label" in tile ? tile.label : "default"}`).toBeTruthy();
      }
      host.remove();
    }
  });

  it("shows the stored value as selected rather than as Default", () => {
    expect(selectedVisual(visualChoiceSet("section-space", []), "none")).toBe("none");
    expect(selectedVisual(visualChoiceSet("button-mobile-width", []), "full")).toBe("full");
    expect(selectedVisual(visualChoiceSet("button-kind", []), undefined)).toBeNull();
  });
});
