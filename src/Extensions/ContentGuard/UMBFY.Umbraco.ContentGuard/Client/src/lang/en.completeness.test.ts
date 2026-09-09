import { describe, expect, it } from "vitest";
import en from "../lang/en.js";

describe("Content Guard English localization completeness", () => {
  const keys = Object.keys(en.contentGuard);

  it("includes required feature namespaces", () => {
    const prefixes = [
      "whereUsed_",
      "safeDelete_",
      "publishGuard_",
      "health_",
      "impact_",
    ];
    for (const prefix of prefixes) {
      expect(keys.some((k) => k.startsWith(prefix))).toBe(true);
    }
  });

  it("has no empty string values", () => {
    for (const [key, value] of Object.entries(en.contentGuard)) {
      expect(typeof value, key).toBe("string");
      expect((value as string).trim().length, key).toBeGreaterThan(0);
    }
  });

  it("covers Impact hardening UX states", () => {
    for (const key of [
      "impact_title",
      "impact_loading",
      "impact_error",
      "impact_emptyTitle",
      "impact_emptyRestricted",
      "impact_emptyFiltered",
      "impact_emptyIndeterminate",
      "impact_restricted",
      "impact_truncated",
      "impact_indexRebuilding",
      "impact_indexUnhealthy",
      "impact_riskLow",
      "impact_riskMedium",
      "impact_riskHigh",
      "impact_riskIndeterminate",
      "impact_summary",
      "impact_resetFilters",
      "impact_riskReasonHighPublished",
      "impact_reference",
      "displayName_thisItem",
      "brand_packageName",
      "brand_tagline",
      "brand_poweredBy",
      "whereUsed_intro",
      "whereUsed_reference",
    ]) {
      expect(keys).toContain(key);
    }
  });

  it("covers Content Health multilingual finding labels", () => {
    for (const key of [
      "health_codeCultureMissing",
      "health_codeCultureUnpublished",
      "health_codeCultureFallback",
      "health_codeCultureIssues",
      "health_filtersTitle",
      "health_findingsTitle",
      "health_effectiveCulture",
      "health_emptyIndeterminate",
      "health_restricted",
      "health_findingMissingTarget",
      "health_findingTrashedTarget",
      "health_alertIssuesTitle",
      "health_resetFilters",
      "health_indexTitle",
      "health_indexRebuild",
      "health_indexRebuildConfirmTitle",
      "health_indexRebuildSuccess",
      "health_indexStaleDetail",
      "health_alertRebuildingTitle",
      "health_alertIndexFailedTitle",
      "health_indexProgressOf",
      "notificationHeadline",
    ]) {
      expect(keys).toContain(key);
    }
  });
});
