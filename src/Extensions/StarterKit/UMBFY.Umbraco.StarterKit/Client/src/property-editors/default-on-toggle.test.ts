import { describe, expect, it } from "vitest";
import { showsAsOn } from "./default-on-toggle.element.js";

describe("default-on toggle (#435)", () => {
  it("shows a block saved before the switch existed as on", () => {
    // `showIntro` is empty on every block created before the composition was added, and the renderer
    // reads an empty value as "show". Umbraco's own toggle would draw this off.
    expect(showsAsOn(undefined)).toBe(true);
    expect(showsAsOn(null)).toBe(true);
  });

  it("keeps an explicit choice", () => {
    expect(showsAsOn(false)).toBe(false);
    expect(showsAsOn(true)).toBe(true);
  });
});
