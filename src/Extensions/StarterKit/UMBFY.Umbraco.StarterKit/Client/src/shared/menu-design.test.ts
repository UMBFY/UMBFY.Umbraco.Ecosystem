import { describe, expect, it } from "vitest";
import { parseChoices, setChoice } from "./choices.js";
import { MENU_CHOICES, menuDefault } from "./menu-design.js";

describe("menu design", () => {
  it("matches the server's choices", () => {
    // Keep in sync with SiteBuilder/Menus/MenuDesign.cs (MenuDesignTests checks the server side).
    expect(Object.fromEntries(Object.entries(MENU_CHOICES).map(([k, v]) => [k, v.map(([id]) => id)]))).toEqual({
      preset: ["compact", "spacious", "rounded", "bordered", "floating", "minimal"],
      width: ["narrow", "standard", "wide"],
      padding: ["tight", "standard", "roomy"],
      itemGap: ["tight", "standard", "loose"],
      background: ["surface", "subtle", "brand", "dark"],
      border: ["none", "thin", "accent"],
      radius: ["none", "small", "medium", "large"],
      shadow: ["none", "subtle", "soft", "elevated", "floating"],
      iconSpacing: ["tight", "standard", "loose"],
      hover: ["tint", "underline", "accent", "text"],
      active: ["bold", "underline", "tint", "accent"],
      animation: ["none", "fade", "slide", "scale"],
    });
  });

  it("parses safely: unknown options, values and booleans are dropped", () => {
    expect(parseChoices('{"preset":"minimal","radius":"9px","css":"x","hideOnScroll":true}', MENU_CHOICES, [])).toEqual({ preset: "minimal" });
    expect(parseChoices("nope", MENU_CHOICES)).toEqual({});
  });

  it("sets and clears choices without mutating", () => {
    const a = setChoice({}, "preset", "floating");
    expect(setChoice(a, "preset", null)).toEqual({});
    expect(a).toEqual({ preset: "floating" });
  });

  it("explains what Default means for each style", () => {
    expect(menuDefault("rounded", "radius")).toBe("Large");
    expect(menuDefault("minimal", "shadow")).toBe("None");
    expect(menuDefault(undefined, "shadow")).toBe("From the theme");
  });
});
