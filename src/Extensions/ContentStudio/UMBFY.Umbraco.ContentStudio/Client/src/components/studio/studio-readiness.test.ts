import { afterEach, describe, expect, it } from "vitest";
import {
  captureOnboardingActivationScope,
  captureOnboardingMutationScope,
  evaluateStudioReadiness,
  isOnboardingActivationScopeCurrent,
  isOnboardingMutationScopeCurrent,
  isSetupStepDone,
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
    expect(isSetupStepDone(report, "website-languages")).toBe(false);
    expect(isSetupStepDone(report, "ai-connection")).toBe(false);
  });

  it("does not set coreComplete when mandatory checks are unavailable even if others are ready", () => {
    const report = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      assignedProfile: { id: "p1", status: "Active" },
      assignedProfileStatus: "Active",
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
      assignedProfile: { id: "p1", status: "Active" },
      assignedProfileStatus: "Active",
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
  });

  it("reports a Draft profile as unfinished without holding AI back", () => {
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
    expect(report.checks.find((c) => c.id === "business-profile")?.requirement).toBe("optional");
    expect(report.coreComplete).toBe(true);
    expect(isSetupStepDone(report, "ai-connection")).toBe(true);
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

  it("does not default unknown or missing profile lifecycle status to Active", () => {
    const missingStatus = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      assignedProfile: { id: "p-unknown" },
    });
    expect(missingStatus.checks.find((c) => c.id === "business-profile")?.status).toBe("incomplete");
    expect(missingStatus.checks.find((c) => c.id === "business-profile")?.bodyKey).toBe(
      "contentStudio_ready_business_profile_incomplete",
    );
    expect(missingStatus.coreComplete).toBe(false);

    const weird = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      assignedProfile: { id: "p-weird", status: "PendingReview" },
      assignedProfileStatus: "PendingReview",
    });
    expect(weird.checks.find((c) => c.id === "business-profile")?.status).toBe("incomplete");
    expect(weird.checks.find((c) => c.id === "business-profile")?.bodyKey).toContain("unknown_status");
    expect(weird.coreComplete).toBe(false);
  });

  it("distinguishes partial mapping evaluation from complete evaluation", () => {
    const partial = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      mappingsConfirmedCount: 2,
      mappingsEvaluationIncomplete: true,
    });
    expect(partial.checks.find((c) => c.id === "semantic-mappings")?.status).toBe("ready");
    expect(partial.checks.find((c) => c.id === "semantic-mappings")?.bodyKey).toContain("partial_eval");

    const complete = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      mappingsConfirmedCount: 2,
      mappingsEvaluationIncomplete: false,
    });
    expect(complete.checks.find((c) => c.id === "semantic-mappings")?.status).toBe("ready");
    expect(complete.checks.find((c) => c.id === "semantic-mappings")?.bodyKey).not.toContain("partial_eval");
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

  it("needs only a website and a working AI connection", () => {
    const ready = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      knowledgeSourceCount: 0,
      providersInstalledCount: 1,
      aiConnectionConfigured: true,
      aiConnectionReady: true,
      credentialOperationsAllowed: true,
      consentActive: true,
    });
    expect(ready.checks.filter((c) => c.requirement === "required").map((c) => c.id)).toEqual([
      "website",
      "culture",
      "ai-providers",
      "ai-connection",
      "credentials-data-protection",
      "consent",
    ]);
    expect(ready.coreComplete).toBe(true);

    const noConsent = evaluateStudioReadiness({
      websitesCount: 1,
      selectedSiteRootKey: "site-a",
      culturesCount: 0,
      providersInstalledCount: 1,
      aiConnectionConfigured: true,
      aiConnectionReady: true,
      credentialOperationsAllowed: true,
      consentActive: false,
    });
    expect(isSetupStepDone(noConsent, "website-languages")).toBe(true);
    expect(isSetupStepDone(noConsent, "ai-connection")).toBe(false);
    expect(isSetupStepDone(undefined, "ai-connection")).toBe(false);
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
      "ai-connection",
      "business-profile",
      "brand-identity",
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

describe("onboarding activation scope", () => {
  it("rejects activation after website switch during confirmation", async () => {
    const captured = captureOnboardingActivationScope({
      selectedSiteRootKey: "site-a",
      selectedCulture: "en-US",
      generation: 2,
      profileId: "profile-1",
      expectedRevision: 4,
      displayName: "Pilot Draft",
    });
    expect(captured).toBeDefined();
    await new Promise((resolve) => setTimeout(resolve, 5));
    expect(
      isOnboardingActivationScopeCurrent(captured!, {
        selectedSiteRootKey: "site-b",
        selectedCulture: "en-US",
        generation: 3,
        assignedProfileId: "profile-1",
        assignedProfileRevision: 4,
        assignedProfileStatus: "Draft",
        canManageBusinessProfiles: true,
      }),
    ).toBe(false);
  });

  it("rejects activation after culture switch during confirmation", async () => {
    const captured = captureOnboardingActivationScope({
      selectedSiteRootKey: "site-a",
      selectedCulture: "en-US",
      generation: 2,
      profileId: "profile-1",
      expectedRevision: 4,
      displayName: "Pilot Draft",
    });
    await new Promise((resolve) => setTimeout(resolve, 5));
    expect(
      isOnboardingActivationScopeCurrent(captured!, {
        selectedSiteRootKey: "site-a",
        selectedCulture: "en-GB",
        generation: 2,
        assignedProfileId: "profile-1",
        assignedProfileRevision: 4,
        assignedProfileStatus: "Draft",
        canManageBusinessProfiles: true,
      }),
    ).toBe(false);
  });

  it("rejects activation after profile reassignment during confirmation", async () => {
    const captured = captureOnboardingActivationScope({
      selectedSiteRootKey: "site-a",
      selectedCulture: "en-US",
      generation: 2,
      profileId: "profile-1",
      expectedRevision: 4,
      displayName: "Pilot Draft",
    });
    await new Promise((resolve) => setTimeout(resolve, 5));
    expect(
      isOnboardingActivationScopeCurrent(captured!, {
        selectedSiteRootKey: "site-a",
        selectedCulture: "en-US",
        generation: 2,
        assignedProfileId: "profile-2",
        assignedProfileRevision: 1,
        assignedProfileStatus: "Draft",
        canManageBusinessProfiles: true,
      }),
    ).toBe(false);
  });

  it("rejects activation after revision change during confirmation", async () => {
    const captured = captureOnboardingActivationScope({
      selectedSiteRootKey: "site-a",
      selectedCulture: "en-US",
      generation: 2,
      profileId: "profile-1",
      expectedRevision: 4,
      displayName: "Pilot Draft",
    });
    await new Promise((resolve) => setTimeout(resolve, 5));
    expect(
      isOnboardingActivationScopeCurrent(captured!, {
        selectedSiteRootKey: "site-a",
        selectedCulture: "en-US",
        generation: 2,
        assignedProfileId: "profile-1",
        assignedProfileRevision: 5,
        assignedProfileStatus: "Draft",
        canManageBusinessProfiles: true,
      }),
    ).toBe(false);
  });

  it("allows activation only when scope, Draft status, rights and revision remain unchanged", async () => {
    const captured = captureOnboardingActivationScope({
      selectedSiteRootKey: "site-a",
      selectedCulture: "en-US",
      generation: 2,
      profileId: "profile-1",
      expectedRevision: 4,
      displayName: "Pilot Draft",
    });
    await new Promise((resolve) => setTimeout(resolve, 5));
    expect(
      isOnboardingActivationScopeCurrent(captured!, {
        selectedSiteRootKey: "site-a",
        selectedCulture: "en-US",
        generation: 2,
        assignedProfileId: "profile-1",
        assignedProfileRevision: 4,
        assignedProfileStatus: "Draft",
        canManageBusinessProfiles: true,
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
    expect(report.coreComplete).toBe(true);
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
    const forSiteB = resolveOnboardingPresentationForSite("site-b");
    expect(forSiteB.hasSavedSession).toBe(false);
    expect(forSiteB.step).toBe("website-languages");
    expect(forSiteB.skippedStepIds).toEqual([]);

    const forSiteA = resolveOnboardingPresentationForSite("site-a");
    expect(forSiteA.hasSavedSession).toBe(true);
    expect(forSiteA.step).toBe("summary");
    expect(forSiteA.skippedStepIds).toEqual(["brand-identity"]);
  });

  it("defaults to website-languages when saved session has no valid step (never inherits another site)", () => {
    writeOnboardingSession({ skippedStepIds: ["brand-identity"], lastStepId: "not-a-real-step" }, "site-c");
    const resolved = resolveOnboardingPresentationForSite("site-c");
    expect(resolved.hasSavedSession).toBe(true);
    expect(resolved.step).toBe("website-languages");
  });
});
