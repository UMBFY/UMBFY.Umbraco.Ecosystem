import { describe, expect, it } from "vitest";
import { UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS } from "./constants.js";

describe("constants", () => {
  it("uses UMBFY Environment Manager section alias", () => {
    expect(UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS).toBe("UMBFY.EnvironmentManager.Section");
  });
});
