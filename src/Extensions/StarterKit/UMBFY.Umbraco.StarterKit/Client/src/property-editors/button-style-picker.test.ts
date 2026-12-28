import { describe, expect, it } from "vitest";
import { currentLook } from "./button-style-picker.element.js";

const v = (value: object) => ({ schemaVersion: "1", mode: "inherit", ...value }) as Parameters<typeof currentLook>[0];

describe("button style picker", () => {
  it("shows Theme default for no look, and for the Primary that starter sites saved without a mode", () => {
    expect(currentLook(v({}))).toBeUndefined();
    expect(currentLook(v({ variant: "primary" }))).toBeUndefined();
  });

  it("keeps any other look selected, with or without a mode", () => {
    expect(currentLook(v({ variant: "secondary" }))).toBe("secondary");
    expect(currentLook(v({ variant: "outline" }))).toBe("outline");
    expect(currentLook(v({ mode: "preset", variant: "primary" }))).toBe("primary");
    expect(currentLook(v({ mode: "preset", variant: "umbfy-button-3" }))).toBe("umbfy-button-3");
  });
});
