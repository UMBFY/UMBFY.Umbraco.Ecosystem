import { describe, expect, it } from "vitest";
import {
  DEFAULT_SORT_DIRECTION,
  DEFAULT_SORT_FIELD,
  getDefaultDirectionForField,
} from "./media-sort.defaults.js";

describe("media sort defaults", () => {
  it("uses upload date descending as the package default", () => {
    expect(DEFAULT_SORT_FIELD).toBe("createDate");
    expect(DEFAULT_SORT_DIRECTION).toBe("desc");
  });

  it("maps field-specific default directions", () => {
    expect(getDefaultDirectionForField("name")).toBe("asc");
    expect(getDefaultDirectionForField("createDate")).toBe("desc");
    expect(getDefaultDirectionForField("umbracoBytes")).toBe("desc");
  });
});
