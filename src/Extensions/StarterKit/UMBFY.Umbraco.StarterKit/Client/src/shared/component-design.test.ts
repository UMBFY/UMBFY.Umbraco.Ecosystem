import { describe, expect, it } from "vitest";
import { parseChoices } from "./choices.js";
import { COMPONENT_CHOICES, componentDefault, matchStyleLook, optionApplies } from "./component-design.js";

describe("component design", () => {
  it("matches the server's choices", () => {
    // Keep in sync with SiteBuilder/Design/ComponentDesign.cs (ComponentDesignTests checks the server side).
    expect(Object.fromEntries(Object.entries(COMPONENT_CHOICES).map(([k, v]) => [k, v.map(([id]) => id)]))).toEqual({
      preset: ["card", "outlined", "elevated", "tinted", "inverted"],
      border: ["none", "thin", "strong", "dashed", "accent"],
      radius: ["none", "small", "medium", "large"],
      shadow: ["none", "subtle", "soft", "elevated"],
      margin: ["none", "small", "medium", "large"],
      density: ["compact", "comfortable", "spacious"],
      columnGap: ["tight", "standard", "loose"],
      animation: ["none", "fade", "slide-up", "slide-left", "slide-right", "scale", "stagger"],
      duration: ["fast", "normal", "slow"],
      delay: ["none", "short", "medium", "long"],
      easing: ["standard", "smooth", "snappy", "gentle"],
      trigger: ["scroll", "load"],
      hover: ["lift", "scale", "border", "shadow", "color"],
      overlap: ["previous", "next", "float"],
      overlapSize: ["small", "medium", "large"],
      overlapMobile: ["off"],
      parallax: ["subtle", "medium", "strong"],
    });
  });

  it("drops unknown options and values", () => {
    expect(parseChoices('{"animation":"bounce","hover":"lift","css":"x"}', COMPONENT_CHOICES, [])).toEqual({ hover: "lift" });
  });

  it("describes every Default", () => {
    for (const option of Object.keys(COMPONENT_CHOICES)) expect(componentDefault(option)).not.toBe("Default");
  });

  it("matches style look shortcuts", () => {
    expect(matchStyleLook({})).toBe("plain");
    expect(matchStyleLook({ preset: "card", radius: "medium", shadow: "soft" })).toBe("card");
    expect(matchStyleLook({ preset: "elevated", radius: "medium", shadow: "elevated" })).toBe("elevated");
    expect(matchStyleLook({ preset: "inverted", radius: "medium" })).toBe("inverted");
    expect(matchStyleLook({ preset: "card", border: "thin" })).toBeNull();
  });
});

describe("options a component has nothing for", () => {
  it("are not offered, unless a saved value needs clearing", () => {
    const text = "A1000001-0005-4000-8000-000000000001";
    expect(optionApplies("hover", text)).toBe(false);
    expect(optionApplies("hover", text, "lift")).toBe(true);
    expect(optionApplies("density", text)).toBe(true);
    expect(optionApplies("hover", undefined)).toBe(true);
  });
});
