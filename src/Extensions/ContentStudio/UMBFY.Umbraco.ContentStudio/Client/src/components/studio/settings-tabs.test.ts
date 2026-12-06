import { describe, expect, it } from "vitest";
import { parseSettingsTabFromSearch } from "./settings-tabs.js";

describe("parseSettingsTabFromSearch", () => {
  it("reads known Settings tabs from onboarding deep links", () => {
    expect(parseSettingsTabFromSearch("?tab=ai")).toBe("ai");
    expect(parseSettingsTabFromSearch("tab=mappings")).toBe("mappings");
    expect(parseSettingsTabFromSearch("?foo=1&tab=security")).toBe("security");
    expect(parseSettingsTabFromSearch("?tab=diagnostics")).toBe("diagnostics");
  });

  it("ignores unknown or missing tab values", () => {
    expect(parseSettingsTabFromSearch("")).toBeUndefined();
    expect(parseSettingsTabFromSearch("?tab=unknown")).toBeUndefined();
    expect(parseSettingsTabFromSearch("?tab=")).toBeUndefined();
  });
});
