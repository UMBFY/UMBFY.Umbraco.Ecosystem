import { describe, expect, it } from "vitest";
import { SCHEMA_VERSION, type LayoutStyleValue } from "../shared/contracts.js";

/** Pure helpers mirroring layout-picker commit rules (toggle clears). */
function toggleAlign(
  current: LayoutStyleValue,
  field: "textAlignment" | "contentAlignment",
  value: string,
): LayoutStyleValue {
  const nextVal = current[field] === value ? undefined : value;
  return {
    schemaVersion: SCHEMA_VERSION,
    mode: "preset",
    containerWidth: current.containerWidth ?? "standard",
    textAlignment: current.textAlignment,
    contentAlignment: current.contentAlignment,
    [field]: nextVal,
  };
}

describe("layout picker alignment", () => {
  it("sets text and vertical alignment independently", () => {
    let v: LayoutStyleValue = { schemaVersion: SCHEMA_VERSION, mode: "inherit" };
    v = toggleAlign(v, "textAlignment", "center");
    expect(v.mode).toBe("preset");
    expect(v.textAlignment).toBe("center");
    expect(v.containerWidth).toBe("standard");

    v = toggleAlign(v, "contentAlignment", "center");
    expect(v.textAlignment).toBe("center");
    expect(v.contentAlignment).toBe("center");
  });

  it("clears alignment when the same chip is clicked again", () => {
    let v: LayoutStyleValue = {
      schemaVersion: SCHEMA_VERSION,
      mode: "preset",
      containerWidth: "wide",
      textAlignment: "end",
      contentAlignment: "stretch",
    };
    v = toggleAlign(v, "textAlignment", "end");
    expect(v.textAlignment).toBeUndefined();
    expect(v.contentAlignment).toBe("stretch");
    expect(v.containerWidth).toBe("wide");
  });
});
