import { describe, expect, it } from "vitest";
import { readAngle } from "./angle-dial.element.js";

describe("angle dial", () => {
  it("reads the whole number the number box stored, so no saved angle changes meaning", () => {
    expect(readAngle(45)).toBe(45);
    expect(readAngle("135")).toBe(135);
    expect(readAngle(0)).toBe(0);
  });

  it("treats nothing as following the theme, not as zero degrees", () => {
    expect(readAngle(undefined)).toBeUndefined();
    expect(readAngle(null)).toBeUndefined();
    expect(readAngle("")).toBeUndefined();
    expect(readAngle("  ")).toBeUndefined();
    expect(readAngle("north")).toBeUndefined();
  });

  it("brings any turn back onto the dial and rounds to a whole degree", () => {
    expect(readAngle(360)).toBe(0);
    expect(readAngle(405)).toBe(45);
    expect(readAngle(-90)).toBe(270);
    expect(readAngle(44.6)).toBe(45);
  });
});
