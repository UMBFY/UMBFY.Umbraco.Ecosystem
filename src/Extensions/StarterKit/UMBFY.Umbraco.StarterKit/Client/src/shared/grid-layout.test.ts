import { describe, expect, it } from "vitest";
import { effectiveGrid, gridFieldsFromConfig } from "./grid-layout.js";

describe("grid layout", () => {
  it("reads configured fields", () => {
    expect(gridFieldsFromConfig("columns, gap,align,visibility")).toEqual(["columns", "gap", "align"]);
    expect(gridFieldsFromConfig(undefined)).toEqual([]);
  });

  it("inherits from the larger device", () => {
    const value = { schemaVersion: "x", base: { columns: "3" }, responsive: { tablet: { columns: "2" } } };
    expect(effectiveGrid(value, "desktop", "columns")).toBe("3");
    expect(effectiveGrid(value, "tablet", "columns")).toBe("2");
    expect(effectiveGrid(value, "mobile", "columns")).toBe("2");
    expect(effectiveGrid(value, "mobile", "gap")).toBeUndefined();
  });
});
