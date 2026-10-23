import { describe, expect, it } from "vitest";
import {
  HEADER_CHOICES,
  glassSettings,
  hasDock,
  isEmptyDesign,
  isGlassAppearance,
  presetDefault,
  setHeaderOption,
  toHeaderDesign,
} from "./header-design.js";

describe("header design", () => {
  it("keeps known choices and drops unknown options and values", () => {
    const d = toHeaderDesign(JSON.stringify({ background: "translucent", radius: "blob", hideOnScroll: true, css: "x{}", width: 3 }));
    expect(d).toEqual({ background: "translucent", hideOnScroll: true });
    expect(toHeaderDesign("not json")).toEqual({});
    expect(toHeaderDesign(null)).toEqual({});
  });

  it("accepts glass appearances and clamps glass numbers", () => {
    const d = toHeaderDesign({
      background: "glass",
      scrolledAppearance: "dark-glass",
      scrollBackground: "change",
      glassOpacity: 999,
      glassBlur: -4,
      glassSaturation: 140,
      glassBorderOpacity: 35,
      glassTransition: true,
    });
    expect(d.background).toBe("glass");
    expect(d.scrolledAppearance).toBe("dark-glass");
    expect(d.scrollBackground).toBe("change");
    expect(d.glassOpacity).toBe(100);
    expect(d.glassBlur).toBe(0);
    expect(d.glassSaturation).toBe(140);
    expect(d.glassBorderOpacity).toBe(35);
    expect(d.glassTransition).toBe(true);
    expect(isGlassAppearance(d.background)).toBe(true);
    expect(glassSettings(d).opacity).toBe(100);
  });

  it("never invents glass from transparent", () => {
    const d = toHeaderDesign({ background: "transparent" });
    expect(d).toEqual({ background: "transparent" });
    expect(isGlassAppearance(d.background)).toBe(false);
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
    expect(Object.fromEntries(Object.entries(HEADER_CHOICES).map(([k, v]) => [k, v.map(([id]) => id)]))).toEqual({
      width: ["standard", "wide", "full"],
      height: ["compact", "standard", "tall"],
      paddingX: ["tight", "standard", "roomy"],
      paddingY: ["none", "small", "medium"],
      logoPosition: ["start", "center"],
      menuAlign: ["start", "center", "end"],
      menuGap: ["tight", "standard", "loose"],
      ctaPosition: ["end", "menu", "hidden"],
      background: ["solid", "translucent", "transparent", "brand", "dark", "glass", "dark-glass", "gradient"],
      borderPosition: ["none", "bottom", "top", "both", "around"],
      borderWidth: ["thin", "medium", "thick"],
      radius: ["none", "small", "medium", "large", "pill"],
      shadow: ["none", "subtle", "soft", "elevated", "floating"],
      offset: ["none", "small", "medium", "large"],
      scrollBackground: ["none", "solid", "elevate", "change"],
      scrolledAppearance: ["solid", "translucent", "transparent", "brand", "dark", "glass", "dark-glass", "gradient"],
      mobileLayout: ["drawer", "fullscreen", "dropdown"],
      dock: ["off", "phone", "tablet", "always"],
      dockStyle: ["bar", "floating"],
      dockBackground: ["solid", "glass", "brand", "dark"],
      dockLabels: ["below", "icons", "text"],
      dockMenu: ["dock", "both", "header"],
      dockAction: ["none", "button", "phone"],
      dockItems: ["3", "4", "5"],
    });
  });

  it("explains what Default means for each Header Style", () => {
    expect(presetDefault("floating", "radius")).toBe("Large");
    expect(presetDefault("standard", "radius")).toBe("Square");
    expect(presetDefault("overlay", "scrollBackground")).toBe("Solid on scroll");
    expect(presetDefault("centered", "menuAlign")).toBe("Centre");
  });

  it("keeps bottom dock choices (0.95) and drops unknown ones", () => {
    const d = toHeaderDesign({ dock: "phone", dockStyle: "floating", dockItems: "9", dockAction: "phone", dockHideOnScroll: true, dockMenu: "x" });
    expect(d).toEqual({ dock: "phone", dockStyle: "floating", dockAction: "phone", dockHideOnScroll: true });
    expect(hasDock(d)).toBe(true);
    expect(hasDock({ dock: "off" })).toBe(false);
    expect(hasDock({})).toBe(false);
    expect(HEADER_CHOICES.dock.map(([v]) => v)).toEqual(["off", "phone", "tablet", "always"]);
    expect(HEADER_CHOICES.dockItems.map(([v]) => v)).toEqual(["3", "4", "5"]);
    expect(presetDefault("standard", "dockMenu")).toBe("In the dock");
  });
});
