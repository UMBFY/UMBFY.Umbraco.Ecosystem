import { describe, expect, it } from "vitest";
import { requireNonEmptyString, umbracoAppPluginsPath } from "./index";

describe("shared backoffice helpers", () => {
  it("rejects empty strings", () => {
    expect(() => requireNonEmptyString("  ", "alias")).toThrow("alias must be a non-empty string.");
    expect(requireNonEmptyString("Umbfy.MediaOrder", "alias")).toBe("Umbfy.MediaOrder");
  });

  it("builds App_Plugins paths using the Umbraco convention", () => {
    expect(umbracoAppPluginsPath("UMBFY.MediaOrder")).toBe("/App_Plugins/UMBFY.MediaOrder/");
  });
});
