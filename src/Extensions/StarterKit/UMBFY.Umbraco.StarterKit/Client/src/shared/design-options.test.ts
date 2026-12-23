import { describe, expect, it } from "vitest";
import {
  designEmptyNote,
  designOptions,
  designSourceKind,
  designSourceLabel,
  designStyleOptions,
} from "./design-options.js";
import type { DesignPalette, DesignScheme } from "../api/design.api.js";

const scheme = (id: string, name: string, extra: Partial<DesignScheme> = {}): DesignScheme => ({
  id,
  name,
  builtIn: true,
  background: "#ffffff",
  foreground: "#111111",
  muted: "#666666",
  link: "#0f766e",
  border: "#dddddd",
  hover: "#0b5a53",
  checks: [{ pair: "text", ratio: 18.1, required: 4.5, passes: true, blocking: false }],
  ...extra,
});

const palette = (over: Partial<DesignPalette> = {}): DesignPalette => ({
  themeName: "Acme",
  schemes: [scheme("page", "Page"), scheme("brand", "Brand", { background: "#c2410c", foreground: "#ffffff" })],
  buttonStyles: [{ id: "umbfy-button-default", name: "Base Button" } as never],
  textPresets: [],
  headingFont: "inter",
  bodyFont: "inter",
  ...over,
});

describe("design picker option sources (V1 issue #434)", () => {
  it("reads the source from the data type, honouring the older registry setting and the picker's own default", () => {
    expect(designSourceKind("schemes")).toBe("schemes");
    expect(designSourceKind("sections")).toBe("sections");
    expect(designSourceKind(undefined)).toBe("buttons");
    expect(designSourceKind(undefined, "schemes")).toBe("schemes");
    expect(designSourceKind("not a source", "fonts")).toBe("fonts");
  });

  it("names each source for assistive technology", () => {
    expect(designSourceLabel("schemes")).toBe("Colour scheme");
    expect(designSourceLabel("sections")).toBe("Band style");
    expect(designSourceLabel("fonts")).toBe("Font");
    expect(designSourceLabel("buttons")).toBe("Button style");
  });

  it("draws each of the theme's schemes, with its own text contrast", () => {
    const options = designOptions("schemes", palette());

    expect(options.map((o) => o.value)).toEqual(["page", "brand"]);
    expect(options[0].help).toBe("AA 18.1:1");
    expect(options[0].ariaLabel).toBe("Page colour scheme");
    expect(options[0].visual).not.toBeUndefined();
  });

  it("falls back to the data type's own values when the palette could not be loaded, with nothing drawn", () => {
    const options = designOptions("schemes", undefined, ["brand-dark", "soft"]);

    expect(options.map((o) => o.label)).toEqual(["Brand dark", "Soft"]);
    expect(designStyleOptions("schemes", undefined, ["brand-dark"]).map((o) => o.id)).toEqual(["brand-dark"]);
  });

  it("offers the built-in button styles when the theme defines none, so a button field is never empty", () => {
    expect(designOptions("buttons", undefined).length).toBeGreaterThan(0);
  });

  it("offers nothing for bands or fonts the theme has not defined, because they have no built-ins", () => {
    expect(designOptions("sections", palette())).toEqual([]);
    expect(designOptions("fonts", palette())).toEqual([]);
  });

  it("explains an empty or unreachable source once the palette has been tried, and never before", () => {
    expect(designEmptyNote("schemes", undefined, false)).toBeUndefined();
    expect(designEmptyNote("schemes", undefined, true)).toContain("listed by name only");
    expect(designEmptyNote("buttons", undefined, true)).toContain("only the stored value is shown");
    expect(designEmptyNote("fonts", palette(), true)).toContain("Font Library is empty");
    expect(designEmptyNote("buttons", palette(), true)).toBeUndefined();
  });
});
