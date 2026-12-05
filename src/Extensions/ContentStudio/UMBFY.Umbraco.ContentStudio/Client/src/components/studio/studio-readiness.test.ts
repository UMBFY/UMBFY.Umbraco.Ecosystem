import { describe, expect, it } from "vitest";
import {
  evaluateStudioReadiness,
  formatReadinessProgress,
  ONBOARDING_STEP_IDS,
} from "./studio-readiness.js";

describe("evaluateStudioReadiness", () => {
  it("marks all checks loading without inventing progress", () => {
    const report = evaluateStudioReadiness({ loading: true });
    expect(report.checks.every((c) => c.status === "loading")).toBe(true);
    expect(report.progress).toEqual({ completed: 0, applicable: 0, ratio: 0 });
    expect(report.coreComplete).toBe(false);
  });

  it("does not treat failed API loads as missing configuration", () => {
    const report = evaluateStudioReadiness({
      websitesFailed: true,
      culturesFailed: true,
      profilesFailed: true,
      aiConnectionsFailed: true,
      knowledgeFailed: true,
      providersFailed: true,
      keyRingFailed: true,
      consentFailed: true,
      mappingsFailed: true,
      businessInfoFailed: true,
      brandFailed: true,
      knowledgeExtractionFailed: true,
    });
    for (const check of report.checks) {
      expect(check.status).toBe("unavailable");
    }
    expect(report.progress.applicable).toBe(0);
    expect(formatReadinessProgress(report.progress)).toBe("0 / 0");
  });

  it("fails closed when culture selection is unresolved", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 2,
      selectedCulture: undefined,
    });
    expect(report.cultureSelection).toBe("unresolved");
    expect(report.checks.find((c) => c.id === "culture")?.status).toBe("incomplete");
  });

  it("treats no configured languages as explicit invariant (ready)", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
    });
    expect(report.cultureSelection).toBe("invariant");
    expect(report.checks.find((c) => c.id === "culture")?.status).toBe("ready");
  });

  it("calculates progress only from applicable required checks", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 2,
      selectedSiteRootKey: "site-a",
      culturesCount: 1,
      selectedCulture: "en-US",
      assignedProfile: { id: "p1" },
      businessInfoMissing: ["Mission"],
      brandMissing: ["Logo"],
      knowledgeSourceCount: 1,
      knowledgeExtractedCount: 0,
      providersInstalledCount: 1,
      aiConnectionReady: true,
      credentialOperationsAllowed: true,
      consentActive: true,
      mappingsConfirmedCount: 0,
    });
    expect(report.checks.find((c) => c.id === "business-information")?.status).toBe("optional");
    expect(report.checks.find((c) => c.id === "brand-guidelines")?.status).toBe("optional");
    expect(report.checks.find((c) => c.id === "semantic-mappings")?.status).toBe("optional");
    expect(report.checks.find((c) => c.id === "knowledge-extraction")?.status).toBe("optional");
    expect(report.progress.completed).toBe(report.progress.applicable);
    expect(report.coreComplete).toBe(true);
  });

  it("marks unauthorized when manage rights are missing", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      canManageBusinessProfiles: false,
      assignedProfile: null,
    });
    expect(report.checks.find((c) => c.id === "business-profile")?.status).toBe("unauthorized");
  });

  it("blocks when no AI providers are installed", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      providersInstalledCount: 0,
    });
    expect(report.checks.find((c) => c.id === "ai-providers")?.status).toBe("blocked");
    expect(report.checks.find((c) => c.id === "ai-connection")?.status).toBe("blocked");
  });

  it("blocks credential ops when Data Protection is not ready (never auto-attest)", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      credentialOperationsAllowed: false,
    });
    expect(report.checks.find((c) => c.id === "credentials-data-protection")?.status).toBe("blocked");
  });

  it("detects welcome candidate for fresh installs", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 1,
      culturesCount: 0,
      knowledgeSourceCount: 0,
      aiConnectionReady: false,
    });
    expect(report.welcomeCandidate).toBe(true);
  });
});

describe("ONBOARDING_STEP_IDS", () => {
  it("covers the seven guided setup steps", () => {
    expect(ONBOARDING_STEP_IDS).toEqual([
      "website-languages",
      "business-profile",
      "brand-identity",
      "ai-connection",
      "website-knowledge",
      "semantic-mappings",
      "summary",
    ]);
  });
});
