import { describe, expect, it } from "vitest";
import { SCHEMA_VERSION, type LayoutStyleValue } from "../shared/contracts.js";
import { applyLayoutChoice, layoutSummary } from "./layout-picker.element.js";

const inherit: LayoutStyleValue = { schemaVersion: SCHEMA_VERSION, mode: "inherit" };

describe("layout picker (0.87)", () => {
  it("sets one choice without fixing the others", () => {
    const v = applyLayoutChoice(inherit, "textAlignment", "center");
    expect(v.mode).toBe("preset");
    expect(v.textAlignment).toBe("center");
    // Before 0.87 the first choice also stored containerWidth "standard".
    expect(v.containerWidth).toBeUndefined();
    expect(layoutSummary(v)).toBe("Centre text");
  });

  it("sets text and vertical alignment independently", () => {
    let v = applyLayoutChoice(inherit, "textAlignment", "center");
    v = applyLayoutChoice(v, "contentAlignment", "stretch");
    v = applyLayoutChoice(v, "containerWidth", "wide");
    expect(v).toMatchObject({ mode: "preset", textAlignment: "center", contentAlignment: "stretch", containerWidth: "wide" });
    expect(layoutSummary(v)).toBe("Wide width · Centre text · Content stretch");
  });

  it("Default clears a choice and goes back to inherit when nothing is left", () => {
    let v = applyLayoutChoice(inherit, "containerWidth", "narrow");
    v = applyLayoutChoice(v, "containerWidth", null);
    expect(v).toEqual(inherit);
    expect(layoutSummary(v)).toBe("Block defaults");
  });

  it("keeps fields the editor does not show", () => {
    const stored: LayoutStyleValue = { schemaVersion: SCHEMA_VERSION, mode: "preset", containerWidth: "wide", mediaPosition: "end" };
    const v = applyLayoutChoice(stored, "containerWidth", null);
    expect(v.mode).toBe("preset");
    expect(v.mediaPosition).toBe("end");
    expect(v.containerWidth).toBeUndefined();
  });

  it("names the older Default width as Standard", () => {
    expect(layoutSummary({ schemaVersion: SCHEMA_VERSION, mode: "preset", containerWidth: "default" })).toBe("Standard width");
  });
});
