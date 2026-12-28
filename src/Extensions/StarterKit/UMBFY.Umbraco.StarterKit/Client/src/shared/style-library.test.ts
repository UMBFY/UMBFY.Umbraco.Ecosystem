import { describe, expect, it } from "vitest";
import type { DesignPalette } from "../api/design.api.js";
import {
  addNamedStyle,
  buttonLook,
  byRole,
  gradientCss,
  namedStyles,
  readBlockList,
  readLibraryConfig,
  removeNamedStyle,
  sectionLook,
  updateNamedStyle,
} from "./style-library.js";

const ELEMENT = "a1000001-0008-4000-8000-0000000000c0";
const stored = JSON.stringify({
  layout: { "Umbraco.BlockList": [{ contentKey: "k2" }, { contentKey: "k1" }] },
  contentData: [
    { key: "k1", contentTypeKey: ELEMENT, values: [{ alias: "styleName", value: "Dark", editorAlias: "Umbraco.TextBox", culture: null, segment: null }, { alias: "styleScheme", value: "dark", editorAlias: "x", culture: null, segment: null }] },
    { key: "k2", contentTypeKey: ELEMENT, values: [{ alias: "styleName", value: "Soft", editorAlias: "Umbraco.TextBox", culture: null, segment: null }] },
  ],
  settingsData: [],
  expose: [{ contentKey: "k1", culture: null, segment: null }, { contentKey: "k2", culture: null, segment: null }],
});

describe("style library", () => {
  it("reads the configuration the server sends as a JSON string", () => {
    const config = readLibraryConfig(JSON.stringify({ kind: "sections", collectionAlias: "c", elementTypeKey: ELEMENT, nameAlias: "styleName", groups: [{ alias: "g", title: "G" }], fields: [{ role: "scheme", group: "g", baseAlias: "b", namedAlias: "n" }] }));
    expect(config?.fields).toHaveLength(1);
    expect(readLibraryConfig("not json")).toBeUndefined();
    expect(readLibraryConfig({ fields: [] })).toBeUndefined();
  });

  it("lists named styles in layout order with their names apart from their values", () => {
    const styles = namedStyles(readBlockList(stored), "styleName");
    expect(styles.map((s) => s.name)).toEqual(["Soft", "Dark"]);
    expect(styles[1].values).toEqual({ styleScheme: "dark" });
  });

  it("updates, adds and removes a style, keeping its key and exposing a new one", () => {
    let value = readBlockList(stored);
    value = updateNamedStyle(value, "k1", "Night", "styleName", { styleScheme: "brand", stylePadding: "" }, { styleScheme: "Umbraco.Plain.String" });
    const k1 = value.contentData.find((c) => c.key === "k1")!;
    expect(k1.values.map((v) => v.alias)).toEqual(["styleName", "styleScheme"]);
    expect(k1.values[1]).toMatchObject({ value: "brand", editorAlias: "Umbraco.Plain.String", culture: null });

    const added = addNamedStyle(value, ELEMENT, "CTA", "styleName", { styleScheme: "accent" }, {}, () => "k3");
    expect(added.key).toBe("k3");
    expect(added.value.layout["Umbraco.BlockList"].map((l) => l.contentKey)).toEqual(["k2", "k1", "k3"]);
    expect(added.value.expose?.some((e) => e.contentKey === "k3")).toBe(true);
    expect(added.value.contentData.at(-1)?.contentTypeKey).toBe(ELEMENT);

    const removed = removeNamedStyle(added.value, "k1");
    expect(removed.contentData.map((c) => c.key)).toEqual(["k2", "k3"]);
    expect(removed.layout["Umbraco.BlockList"].map((l) => l.contentKey)).toEqual(["k2", "k3"]);
    expect(removed.expose?.map((e) => e.contentKey)).toEqual(["k2", "k3"]);
  });

  it("starts an empty collection with a Block List layout", () => {
    const { value } = addNamedStyle(readBlockList(undefined), ELEMENT, "First", "styleName", {}, {}, () => "k1");
    expect(Object.keys(value.layout)).toEqual(["Umbraco.BlockList"]);
    expect(value.contentData[0].values).toEqual([{ editorAlias: "Umbraco.Plain.String", culture: null, segment: null, alias: "styleName", value: "First" }]);
  });

  it("draws a named style over the base, and gradients as the server does", () => {
    const palette = {
      schemes: [
        { id: "dark", background: "#111111", foreground: "#fafafa", muted: "#aaaaaa", link: "#93c5fd", border: "#333333", hover: "#bfdbfe" },
        { id: "brand", background: "#2563eb", foreground: "#ffffff", muted: "#dbeafe", link: "#ffffff", border: "#1d4ed8", hover: "#e0e7ff" },
      ],
      buttonStyles: [],
    } as unknown as DesignPalette;
    // Choice fields store a one-item array; an empty one follows the base.
    const look = sectionLook({ headingColor: "#ff0000", padding: [] }, { scheme: ["dark"], padding: ["spacious"], radius: "large" }, palette);
    expect(look).toMatchObject({ background: "#111111", heading: "#ff0000", text: "#fafafa", padding: "48px", radius: "24px" });
    expect(sectionLook({ gradientFrom: "brand", gradientTo: "dark", gradientType: "conic", gradientAngle: 45 }, {}, palette).background)
      .toBe("conic-gradient(from 45deg at 50% 50%,#2563eb,#111111,#2563eb)");
    expect(gradientCss(undefined, undefined, "#000", "#fff")).toBe("linear-gradient(135deg,#000,#fff)");
  });

  it("maps values by alias to roles for the base or a named style", () => {
    const config = readLibraryConfig({ kind: "sections", collectionAlias: "c", elementTypeKey: ELEMENT, groups: [], fields: [{ role: "scheme", group: "g", baseAlias: "sectionBaseScheme", namedAlias: "styleScheme" }] })!;
    expect(byRole(config, { sectionBaseScheme: "dark", styleScheme: "x" }, "base")).toEqual({ scheme: "dark" });
    expect(byRole(config, { styleScheme: "brand" }, "named")).toEqual({ scheme: "brand" });
  });

  it("draws a button over the base: kind, scheme, hover and shape", () => {
    const palette = {
      schemes: [{ id: "brand", background: "#2563eb", foreground: "#ffffff", muted: "#dbeafe", link: "#fff", border: "#1d4ed8", hover: "#1d4ed8" }],
      buttonStyles: [],
      headingFont: "Inter",
      bodyFont: "Lora",
    } as unknown as DesignPalette;
    const solid = buttonLook({}, { shape: ["pill"], case: ["uppercase"] }, palette);
    expect(solid).toMatchObject({ kind: "solid", fill: "#2563eb", label: "#ffffff", hoverFill: "#1d4ed8", radius: "999px", textTransform: "uppercase" });
    const outline = buttonLook({ base: ["outline"], hoverEffect: ["lift"], font: ["heading"] }, { shape: ["pill"] }, palette);
    expect(outline).toMatchObject({ kind: "outline", fill: "transparent", label: "#2563eb", border: "#2563eb", borderWidth: "2px", hoverTransform: "translateY(-2px)", font: "Inter", radius: "999px" });
    const gradient = buttonLook({ gradientFrom: "#000000", gradientTo: "#ffffff", gradientAngle: 90 }, {}, palette);
    expect(gradient.fill).toBe("linear-gradient(90deg,#000000,#ffffff)");
    // Its own fill and no hover colour: hover darkens that fill instead of jumping to the scheme's hover.
    expect(buttonLook({ background: "#dc7979" }, {}, palette).hoverFill).toBe("color-mix(in srgb,#dc7979 86%,#000)");
  });

  it("stores a name held by a dropdown as a one-item array, as the dropdown does", () => {
    const empty = readBlockList(undefined);
    const added = addNamedStyle(empty, "k", "h2", "typeRole", { typeRoleWeight: ["800"] }, { typeRole: "Umbraco.DropDown.Flexible" }, () => "n1");
    const values = added.value.contentData[0].values ?? [];
    expect(values.find((v) => v.alias === "typeRole")?.value).toEqual(["h2"]);
    expect(namedStyles(added.value, "typeRole")[0].name).toBe("h2");
    const plain = addNamedStyle(empty, "k", "Dark band", "styleName", {}, {}, () => "n2");
    expect(plain.value.contentData[0].values?.[0].value).toBe("Dark band");
  });
});
