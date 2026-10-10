import { describe, expect, it } from "vitest";
import { HEADER_CHOICES, isEmptyDesign, presetDefault, setHeaderOption, toHeaderDesign } from "./header-design.js";

describe("header design", () => {
  it("keeps known choices and drops unknown options and values", () => {
    const d = toHeaderDesign(JSON.stringify({ background: "translucent", radius: "blob", hideOnScroll: true, css: "x{}", width: 3 }));
    expect(d).toEqual({ background: "translucent", hideOnScroll: true });
    expect(toHeaderDesign("not json")).toEqual({});
    expect(toHeaderDesign(null)).toEqual({});
  });

  it("sets and clears choices without mutating", () => {
    const a = setHeaderOption({}, "mobileLayout", "fullscreen");
    expect(a).toEqual({ mobileLayout: "fullscreen" });
    const b = setHeaderOption(a, "mobileLayout", null);
    expect(b).toEqual({});
    expect(a).toEqual({ mobileLayout: "fullscreen" });
    expect(isEmptyDesign(b)).toBe(true);
  });

  it("matches the server's choices", () => {
    // Keep in sync with SiteBuilder/Header/HeaderDesign.cs (HeaderDesignTests checks the server side).
    expect(Object.fromEntries(Object.entries(HEADER_CHOICES).map(([k, v]) => [k, v.map(([id]) => id)]))).toEqual({
      width: ["standard", "wide", "full"],
      height: ["compact", "standard", "tall"],
      paddingX: ["tight", "standard", "roomy"],
      paddingY: ["none", "small", "medium"],
      logoPosition: ["start", "center"],
      menuAlign: ["start", "center", "end"],
      menuGap: ["tight", "standard", "loose"],
      ctaPosition: ["end", "menu", "hidden"],
      background: ["solid", "translucent", "transparent", "brand", "dark"],
      borderPosition: ["none", "bottom", "top", "both", "around"],
      borderWidth: ["thin", "medium", "thick"],
      radius: ["none", "small", "medium", "large", "pill"],
      shadow: ["none", "subtle", "soft", "elevated", "floating"],
      offset: ["none", "small", "medium", "large"],
      scrollBackground: ["none", "solid", "elevate"],
      mobileLayout: ["drawer", "fullscreen", "dropdown"],
    });
  });

  it("explains what Default means for each Header Style", () => {
    expect(presetDefault("floating", "radius")).toBe("Large");
    expect(presetDefault("standard", "radius")).toBe("Square");
    expect(presetDefault("overlay", "scrollBackground")).toBe("Solid");
    expect(presetDefault("centered", "menuAlign")).toBe("Centre");
  });
});
