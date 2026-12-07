import { describe, expect, it } from "vitest";
import { dropdownFlexibleValue, readDropdownLabel } from "./dropdown-flexible.js";

describe("dropdown-flexible", () => {
  it("reads the first non-empty label from arrays and JSON strings", () => {
    expect(readDropdownLabel(["Pills"])).toBe("Pills");
    expect(readDropdownLabel('["Underline"]')).toBe("Underline");
    expect(readDropdownLabel("Simple")).toBe("Simple");
  });

  it("treats empty arrays and blank entries as no selection", () => {
    expect(readDropdownLabel([])).toBeUndefined();
    expect(readDropdownLabel([""])).toBeUndefined();
    expect(readDropdownLabel(null)).toBeUndefined();
    expect(readDropdownLabel(undefined)).toBeUndefined();
  });

  it("stores undefined when cleared so DropDown.Flexible can turn off", () => {
    expect(dropdownFlexibleValue("Matomo")).toEqual(["Matomo"]);
    expect(dropdownFlexibleValue(undefined)).toBeUndefined();
  });
});
