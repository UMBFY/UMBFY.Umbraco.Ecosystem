import { describe, expect, it } from "vitest";
import {
  analyticsProviderCatalog,
  describeAnalyticsProvider,
  isNoneAnalyticsLabel,
} from "./analytics-providers.js";

describe("analytics providers", () => {
  it("describes every selectable label", () => {
    const labels = [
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

  it("drops legacy None from the catalog and falls back to shipped providers", () => {
    expect(isNoneAnalyticsLabel("None")).toBe(true);
    expect(isNoneAnalyticsLabel("")).toBe(true);
    expect(analyticsProviderCatalog(["None", "Matomo"]).map((p) => p.label)).toEqual(["Matomo"]);
    expect(analyticsProviderCatalog([]).map((p) => p.label)).toEqual([
      "Google Analytics 4",
      "Google Tag Manager",
      "Plausible (cookieless)",
      "Matomo",
    ]);
  });
});
