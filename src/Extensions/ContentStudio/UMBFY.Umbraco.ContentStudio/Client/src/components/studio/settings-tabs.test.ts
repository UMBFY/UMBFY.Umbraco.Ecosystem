import { describe, expect, it } from "vitest";
import { asksForAiConnections, parseSettingsTabFromSearch } from "./settings-tabs.js";

describe("parseSettingsTabFromSearch", () => {
  it("reads known Settings tabs from onboarding deep links", () => {
    expect(parseSettingsTabFromSearch("tab=mappings")).toBe("mappings");
    expect(parseSettingsTabFromSearch("?foo=1&tab=security")).toBe("security");
    expect(parseSettingsTabFromSearch("?tab=diagnostics")).toBe("diagnostics");
  });

  it("recognises links from before the AI connections had their own page", () => {
    expect(asksForAiConnections("?tab=ai")).toBe(true);
    expect(asksForAiConnections("?tab=mappings")).toBe(false);
    expect(parseSettingsTabFromSearch("?tab=ai")).toBeUndefined();
  });

  it("ignores unknown or missing tab values", () => {
    expect(parseSettingsTabFromSearch("")).toBeUndefined();
    expect(parseSettingsTabFromSearch("?tab=unknown")).toBeUndefined();
    expect(parseSettingsTabFromSearch("?tab=")).toBeUndefined();
  });
});
