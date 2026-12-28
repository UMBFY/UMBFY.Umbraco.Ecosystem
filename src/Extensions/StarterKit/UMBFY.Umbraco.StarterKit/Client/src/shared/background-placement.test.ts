import { describe, expect, it } from "vitest";
import { fitLabel, normalizePlacement, PLACEMENT_ANCHORS } from "./background-placement.js";

describe("background placement", () => {
  it("maps legacy edge positions onto the 3×3 pad", () => {
    expect(normalizePlacement(undefined)).toBe("center");
    expect(normalizePlacement("")).toBe("center");
    expect(normalizePlacement("top")).toBe("top center");
    expect(normalizePlacement("left")).toBe("center left");
    expect(normalizePlacement("top left")).toBe("top left");
  });

  it("exposes nine anchors", () => {
    expect(PLACEMENT_ANCHORS).toHaveLength(9);
    expect(fitLabel("contain")).toContain("whole");
    expect(fitLabel("cover")).toContain("Fill");
  });
});
