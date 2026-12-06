import { afterEach, describe, expect, it } from "vitest";
import {
  captureOnboardingMutationScope,
  evaluateStudioReadiness,
  formatReadinessProgress,
  isOnboardingMutationScopeCurrent,
  ONBOARDING_STEP_IDS,
  resolveOnboardingPresentationForSite,
  writeOnboardingSession,
} from "./studio-readiness.js";

describe("evaluateStudioReadiness", () => {
  it("marks all checks loading without inventing progress", () => {
    const report = evaluateStudioReadiness({ loading: true });
    expect(report.checks.every((c) => c.status === "loading")).toBe(true);
    expect(report.progress.ratio).toBe(0);
    expect(report.progress.unresolved).toBeGreaterThan(0);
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
    expect(report.progress.unresolved).toBeGreaterThan(0);
    expect(report.coreComplete).toBe(false);
    expect(formatReadinessProgress(report.progress)).toContain("unavailable");
  });

  it("does not set coreComplete when mandatory checks are unavailable even if others are ready", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      assignedProfile: { id: "p1" },
      knowledgeSourceCount: 2,
      providersInstalledCount: 1,
      aiConnectionReady: true,
      // Security / consent unresolved:
      keyRingFailed: true,
      consentFailed: true,
    });
    expect(report.checks.find((c) => c.id === "credentials-data-protection")?.status).toBe("unavailable");
    expect(report.checks.find((c) => c.id === "consent")?.status).toBe("unavailable");
    expect(report.checks.find((c) => c.id === "website")?.status).toBe("ready");
    expect(report.coreComplete).toBe(false);
    expect(report.progress.ratio).toBe(0);
  });

  it("does not report full readiness for unverified AI connections", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      assignedProfile: { id: "p1" },
      knowledgeSourceCount: 1,
      providersInstalledCount: 1,
      aiConnectionReady: false,
      credentialOperationsAllowed: true,
      consentActive: false,
    });
    expect(report.checks.find((c) => c.id === "ai-connection")?.status).toBe("incomplete");
    expect(report.checks.find((c) => c.id === "consent")?.status).toBe("incomplete");
    expect(report.coreComplete).toBe(false);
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

  it("calculates progress only from applicable required checks and completes when all required are ready", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 2,
      selectedSiteRootKey: "site-a",
      culturesCount: 1,
      selectedCulture: "en-US",
      assignedProfile: { id: "p1", status: "Active" },
      assignedProfileStatus: "Active",
      businessInfoMissing: ["Mission"],
      brandMissing: ["Logo"],
      knowledgeSourceCount: 1,
      knowledgeExtractedCount: 0,
      providersInstalledCount: 1,
      aiConnectionConfigured: true,
      aiConnectionReady: true,
      credentialOperationsAllowed: true,
      consentActive: true,
      mappingsConfirmedCount: 0,
      mappingsSuggestedCount: 3,
    });
    expect(report.checks.find((c) => c.id === "business-information")?.status).toBe("optional");
    expect(report.checks.find((c) => c.id === "semantic-mappings")?.status).toBe("optional");
    expect(report.progress.unresolved).toBe(0);
    expect(report.progress.completed).toBe(report.progress.applicable);
    expect(report.coreComplete).toBe(true);
    expect(report.reviewCandidate).toBe(true);
  });

  it("does not complete readiness for a Draft assigned profile", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      assignedProfile: { id: "p-draft", status: "Draft" },
      assignedProfileStatus: "Draft",
      knowledgeSourceCount: 1,
      providersInstalledCount: 1,
      aiConnectionConfigured: true,
      aiConnectionReady: true,
      credentialOperationsAllowed: true,
      consentActive: true,
    });
    expect(report.checks.find((c) => c.id === "business-profile")?.status).toBe("incomplete");
    expect(report.checks.find((c) => c.id === "business-profile")?.bodyKey).toContain("draft");
    expect(report.coreComplete).toBe(false);
    expect(report.reviewCandidate).toBe(false);
  });

  it("blocks Archived assigned profiles", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      assignedProfile: { id: "p-arch", status: "Archived" },
      assignedProfileStatus: "Archived",
    });
    expect(report.checks.find((c) => c.id === "business-profile")?.status).toBe("blocked");
    expect(report.coreComplete).toBe(false);
  });

  it("keeps configured-but-not-operational AI distinct from ready", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      providersInstalledCount: 1,
      aiConnectionConfigured: true,
      aiConnectionReady: false,
    });
    expect(report.checks.find((c) => c.id === "ai-connection")?.status).toBe("incomplete");
    expect(report.checks.find((c) => c.id === "ai-connection")?.bodyKey).toContain("configured_not_operational");
  });

  it("marks existing confirmed write-eligible mappings as ready", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      mappingsConfirmedCount: 2,
      mappingsSuggestedCount: 1,
    });
    expect(report.checks.find((c) => c.id === "semantic-mappings")?.status).toBe("ready");
  });

  it("marks unauthorized when manage rights are missing", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      canManageBusinessProfiles: false,
      assignedProfile: null,
      canManageConsent: false,
      consentActive: false,
      aiConnectionReady: true,
      canManageMappings: false,
      mappingsConfirmedCount: 0,
    });
    expect(report.checks.find((c) => c.id === "business-profile")?.status).toBe("unauthorized");
    expect(report.checks.find((c) => c.id === "consent")?.status).toBe("unauthorized");
    expect(report.checks.find((c) => c.id === "semantic-mappings")?.status).toBe("unauthorized");
    expect(report.coreComplete).toBe(false);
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
    expect(report.reviewCandidate).toBe(false);
  });

  it("treats scoped knowledge failures as unavailable rather than complete", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      assignedProfile: { id: "p1" },
      knowledgeFailed: true,
    });
    expect(report.checks.find((c) => c.id === "knowledge-sources")?.status).toBe("unavailable");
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

describe("onboarding mutation scope", () => {
  it("rejects stale assignments after a website switch during delayed create", async () => {
    const captured = captureOnboardingMutationScope({
      selectedSiteRootKey: "site-a",
      selectedCulture: "en-US",
      generation: 3,
    });

    // Simulate delayed modal completion after the user switched websites.
    await new Promise((resolve) => setTimeout(resolve, 5));
    expect(
      isOnboardingMutationScopeCurrent(captured, {
        selectedSiteRootKey: "site-b",
        generation: 4,
      }),
    ).toBe(false);
    expect(
      isOnboardingMutationScopeCurrent(captured, {
        selectedSiteRootKey: "site-a",
        generation: 3,
      }),
    ).toBe(true);
  });

  it("keeps scope current for same website/generation after delayed configuration refresh", async () => {
    const captured = captureOnboardingMutationScope({
      selectedSiteRootKey: "site-a",
      selectedCulture: "en-US",
      generation: 7,
    });
    await new Promise((resolve) => setTimeout(resolve, 5));
    // Profile/consent/mapping mutations must refresh readiness even when generation is unchanged.
    expect(
      isOnboardingMutationScopeCurrent(captured, {
        selectedSiteRootKey: "site-a",
        generation: 7,
      }),
    ).toBe(true);
  });
});

describe("shared profile readiness signals", () => {
  it("treats scoped zero knowledge as incomplete even when another website may have sources", () => {
    // Caller must pass filterKnowledgeSourcesForStudioScope counts — never another site's inventory.
    const report = evaluateStudioReadiness({
      websitesCount: 2,
      selectedSiteRootKey: "site-b",
      culturesCount: 0,
      assignedProfile: { id: "shared-profile", status: "Active" },
      assignedProfileStatus: "Active",
      knowledgeSourceCount: 0,
      providersInstalledCount: 1,
      aiConnectionReady: true,
      credentialOperationsAllowed: true,
      consentActive: true,
    });
    expect(report.checks.find((c) => c.id === "knowledge-sources")?.status).toBe("incomplete");
    expect(report.coreComplete).toBe(false);
  });
});

describe("website-specific onboarding resume", () => {
  afterEach(() => {
    try {
      globalThis.sessionStorage?.clear();
    } catch {
      // ignore
    }
  });

  it("resets to website-languages when the target website has no saved session", () => {
    writeOnboardingSession({ lastStepId: "summary", skippedStepIds: ["brand-identity"] }, "site-a");
    const forSiteB = resolveOnboardingPresentationForSite("site-b", {
      step: "summary",
      skippedStepIds: ["brand-identity"],
      reviewMode: true,
    });
    expect(forSiteB.hasSavedSession).toBe(false);
    expect(forSiteB.step).toBe("website-languages");
    expect(forSiteB.skippedStepIds).toEqual([]);
    expect(forSiteB.reviewMode).toBe(false);

    const forSiteA = resolveOnboardingPresentationForSite("site-a");
    expect(forSiteA.hasSavedSession).toBe(true);
    expect(forSiteA.step).toBe("summary");
    expect(forSiteA.skippedStepIds).toEqual(["brand-identity"]);
  });
});
