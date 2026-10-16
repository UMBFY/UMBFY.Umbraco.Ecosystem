import { describe, expect, it } from "vitest";
import { analyticsProviderCatalog, describeAnalyticsProvider } from "./analytics-providers.js";

describe("analytics providers", () => {
  it("describes every shipped label", () => {
    const labels = [
      "None",
      "Google Analytics 4",
      "Google Tag Manager",
      "Plausible (cookieless)",
      "Matomo",
    ];
    for (const label of labels) {
      const info = describeAnalyticsProvider(label);
      expect(info.label).toBe(label);
      expect(info.title.length).toBeGreaterThan(0);
    }
    expect(describeAnalyticsProvider("Plausible (cookieless)").needsConsent).toBe(false);
    expect(describeAnalyticsProvider("Google Analytics 4").needsConsent).toBe(true);
  });

  it("keeps catalog order from the data type items", () => {
    expect(analyticsProviderCatalog(["Matomo", "None"]).map((p) => p.label)).toEqual(["Matomo", "None"]);
  });
});
