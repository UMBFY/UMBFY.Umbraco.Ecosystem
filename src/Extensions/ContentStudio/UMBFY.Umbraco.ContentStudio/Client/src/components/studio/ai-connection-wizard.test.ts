import { describe, expect, it } from "vitest";
import {
  AI_CONNECTION_WIZARD_STEPS,
  captureStudioSelection,
  chatgptAccountAuthorizationOption,
  claimCreatedConnectionOwnership,
  consentCategoriesChanged,
  defaultAuthenticationMode,
  defaultEndpointForProvider,
  freeConnectionName,
  evaluateConnectionReadiness,
  finishIntentShouldEnable,
  isMetadataOnlyConnectionChange,
  isSecuritySensitiveConnectionChange,
  isStudioSelectionCurrent,
  isEverydayField,
  outboundHostSettingFor,
  previousWizardStep,
  resolveFinishEnablementIntent,
  sanitizeProviderMessage,
  settingsRecordChanged,
  shouldCleanupCreatedConnection,
  shouldDeleteAfterCancelledEnable,
  shouldDisableAfterCancelledEnable,
  shouldDisableBeforeSecurityEdit,
  shouldInvalidateConsent,
  canReplaceConsentForRequestedScope,
  consentMatchesAuthoritativeRequirements,
  findExactActiveConsentForScope,
  isActiveConsentAlreadyExistsConflict,
  matchingActiveConsent,
  resolveConsentGrantConflict,
  shouldAbortConsentMutation,
  shouldReconcileCancelledEnablement,
  shouldRestoreEnablementOnFinish,
  usesSimplifiedCredentialForm,
} from "./ai-connection-wizard.js";

describe("ai-connection-wizard helpers", () => {
  it("suggests a connection name that is still free", () => {
    expect(freeConnectionName("OpenRouter", [])).toBe("OpenRouter");
    expect(freeConnectionName("OpenRouter", ["openrouter ", "OpenRouter 2"])).toBe("OpenRouter 3");
  });

  it("asks for a key only when the service has one address", () => {
    const fixed = { providerId: "a", fixedEndpoint: "https://ai.example.com/v1" };
    expect(usesSimplifiedCredentialForm(fixed)).toBe(true);
    expect(defaultEndpointForProvider(fixed)).toBe("https://ai.example.com/v1");
    expect(defaultAuthenticationMode(fixed, ["BearerToken", "ApiKeyHeader"])).toBe("ApiKeyHeader");
    expect(usesSimplifiedCredentialForm({ providerId: "b", fixedEndpoint: null })).toBe(false);
    expect(defaultEndpointForProvider({ providerId: "b" })).toBe("");
    expect(defaultAuthenticationMode({ providerId: "b" }, ["BearerToken", "ApiKeyHeader"])).toBe("BearerToken");
  });

  it("asks for the connection, then the model, then consent", () => {
    expect(AI_CONNECTION_WIZARD_STEPS).toEqual(["connect", "model", "consent"]);
    expect(previousWizardStep("consent")).toBe("model");
    expect(previousWizardStep("model")).toBe("connect");
    expect(previousWizardStep("connect")).toBeUndefined();
  });

  it("shows the picture model and required fields without opening more settings", () => {
    expect(isEverydayField({ fieldId: "image-model", kind: "Text", required: false })).toBe(true);
    expect(isEverydayField({ fieldId: "tenant", kind: "Text", required: true })).toBe(true);
    expect(isEverydayField({ fieldId: "image-format", kind: "SingleSelect", required: false })).toBe(false);
    expect(isEverydayField({ fieldId: "organization", kind: "Text", required: false })).toBe(false);
  });

  it("offers the exact setting only when the address is not allowed", () => {
    const blocked = "The endpoint host 'ai.example.com' (port 8443) is not in the deployment allowlist.";
    expect(JSON.parse(outboundHostSettingFor(blocked, "https://ai.example.com:8443/v1")!)).toEqual({
      UMBFY: { ContentStudio: { Ai: { AllowedOutboundHosts: ["ai.example.com:8443"] } } },
    });
    expect(outboundHostSettingFor("The key was refused.", "https://ai.example.com/v1")).toBeUndefined();
    expect(outboundHostSettingFor(blocked, "not an address")).toBeUndefined();
  });

  it("rejects stale Studio selection independently of editable connection scope", () => {
    const captured = captureStudioSelection({ selectedSiteRootKey: "site-a", generation: 3 });
    expect(captured).toEqual({ selectedSiteRootKey: "site-a", generation: 3 });
    expect(isStudioSelectionCurrent(captured!, { selectedSiteRootKey: "site-a", generation: 3 })).toBe(true);
    expect(isStudioSelectionCurrent(captured!, { selectedSiteRootKey: "site-a", generation: 4 })).toBe(false);
    expect(isStudioSelectionCurrent(captured!, { selectedSiteRootKey: "site-b", generation: 3 })).toBe(false);
  });

  it("does not treat model discovery alone as operational readiness", () => {
    const partial = evaluateConnectionReadiness({
      connectionSaved: true,
      credentialState: "Configured",
      testHealthy: true,
      modelsDiscovered: true,
      modelId: "",
      consentActive: false,
      enabled: true,
      status: "Available",
      keyRingAllowed: true,
      providerInstalled: true,
    });
    expect(partial.modelDiscoverySucceeded).toBe(true);
    expect(partial.operationallyAvailable).toBe(false);
    expect(partial.blockedReason).toBe("model");

    const ready = evaluateConnectionReadiness({
      connectionSaved: true,
      credentialState: "Configured",
      testHealthy: true,
      modelsDiscovered: true,
      modelId: "gpt-4.1-mini",
      consentActive: true,
      enabled: true,
      status: "Available",
      keyRingAllowed: true,
      providerInstalled: true,
    });
    expect(ready.operationallyAvailable).toBe(true);
    expect(ready.readyToEnable).toBe(true);
  });

  it("does not allow manual model selection to bypass failed verification", () => {
    const failed = evaluateConnectionReadiness({
      connectionSaved: true,
      credentialState: "Configured",
      testHealthy: false,
      modelsDiscovered: false,
      modelId: "gpt-4.1-mini",
      consentActive: true,
      enabled: false,
      keyRingAllowed: true,
      providerInstalled: true,
    });
    expect(failed.authenticationVerified).toBe(false);
    expect(failed.readyToEnable).toBe(false);
    expect(failed.operationallyAvailable).toBe(false);
    expect(failed.blockedReason).toBe("unverified");
  });

  it("marks verified incomplete setups as ready to enable but not operational until enabled", () => {
    const pending = evaluateConnectionReadiness({
      connectionSaved: true,
      credentialState: "Configured",
      testHealthy: true,
      modelsDiscovered: true,
      modelId: "pilot-fake-seo-v1",
      consentActive: true,
      enabled: false,
      status: "Available",
      keyRingAllowed: true,
      providerInstalled: true,
    });
    expect(pending.readyToEnable).toBe(true);
    expect(pending.operationallyAvailable).toBe(false);
    expect(pending.blockedReason).toBe("disabled");
  });

  it("treats TrustedLocal NotRequired credentials as configured", () => {
    const local = evaluateConnectionReadiness({
      connectionSaved: true,
      credentialState: "NotRequired",
      testHealthy: true,
      modelId: "pilot-fake-seo-v1",
      consentActive: true,
      enabled: true,
      providerInstalled: true,
      keyRingAllowed: true,
    });
    expect(local.credentialsConfigured).toBe(true);
    expect(local.operationallyAvailable).toBe(true);
  });

  it("redacts secrets from provider messages", () => {
    expect(sanitizeProviderMessage("invalid sk-abc1234567890xyz")).toContain("sk-***");
    expect(sanitizeProviderMessage("Bearer abc.def.ghi")).toContain("Bearer ***");
  });

  it("keeps ChatGPT account authorization informational when not operational", () => {
    const option = chatgptAccountAuthorizationOption(false);
    expect(option.operational).toBe(false);
    expect(option.mode).toBe("OAuthAuthorizationCodePkce");
    expect(option.explanation.toLowerCase()).toContain("plus or pro");
    expect(option.explanation.toLowerCase()).toContain("foundation");
  });

  it("claims create ownership immediately and cleans up after cancel or stale Studio", () => {
    const ownership = claimCreatedConnectionOwnership({ id: "c1", revision: 2 });
    expect(ownership).toEqual({ connectionId: "c1", revision: 2 });
    expect(
      shouldCleanupCreatedConnection({
        ownership,
        setupCompleted: false,
        alreadyCleaned: false,
        cancelledOrDisconnected: true,
        studioGuardStale: false,
      }),
    ).toBe(true);
    expect(
      shouldCleanupCreatedConnection({
        ownership,
        setupCompleted: false,
        alreadyCleaned: false,
        cancelledOrDisconnected: false,
        studioGuardStale: true,
      }),
    ).toBe(true);
    expect(
      shouldCleanupCreatedConnection({
        ownership,
        setupCompleted: true,
        alreadyCleaned: false,
        cancelledOrDisconnected: true,
        studioGuardStale: true,
      }),
    ).toBe(false);
    expect(
      shouldCleanupCreatedConnection({
        ownership,
        setupCompleted: false,
        alreadyCleaned: true,
        cancelledOrDisconnected: true,
        studioGuardStale: true,
      }),
    ).toBe(false);
  });

  it("disables enabled connections before security-sensitive edits and restores only after verify+consent", () => {
    expect(
      isSecuritySensitiveConnectionChange({ replaceSecret: true }),
    ).toBe(true);
    expect(
      isSecuritySensitiveConnectionChange({ endpointChanged: true }),
    ).toBe(true);
    expect(
      isMetadataOnlyConnectionChange({
        displayNameChanged: true,
        securitySensitive: false,
        siteScopeChanged: false,
      }),
    ).toBe(true);
    expect(
      shouldDisableBeforeSecurityEdit({ currentlyEnabled: true, securitySensitive: true }),
    ).toBe(true);
    expect(
      shouldDisableBeforeSecurityEdit({ currentlyEnabled: true, securitySensitive: false }),
    ).toBe(false);
    expect(
      shouldRestoreEnablementOnFinish({
        wasEnabledAtEditOpen: true,
        disabledForSecurityEdit: true,
        authenticationVerified: true,
        consentRecorded: true,
      }),
    ).toBe(true);
    expect(
      shouldRestoreEnablementOnFinish({
        wasEnabledAtEditOpen: true,
        disabledForSecurityEdit: true,
        authenticationVerified: false,
        consentRecorded: true,
      }),
    ).toBe(false);
  });

  it("invalidates consent when scope, destination, auth, categories or policy change", () => {
    expect(shouldInvalidateConsent({ siteScopeChanged: true })).toBe(true);
    expect(shouldInvalidateConsent({ endpointChanged: true })).toBe(true);
    expect(shouldInvalidateConsent({ authenticationModeChanged: true })).toBe(true);
    expect(shouldInvalidateConsent({ categoriesChanged: true })).toBe(true);
    expect(shouldInvalidateConsent({ policyVersionChanged: true })).toBe(true);
    expect(shouldInvalidateConsent({ replaceSecret: true })).toBe(true);
    expect(shouldInvalidateConsent({})).toBe(false);
    expect(settingsRecordChanged({ region: "eu" }, { region: "us" })).toBe(true);
    expect(settingsRecordChanged({ region: "eu" }, { region: "eu" })).toBe(false);
    expect(consentCategoriesChanged(["a", "b"], ["b", "a"])).toBe(false);
    expect(consentCategoriesChanged(["a"], ["a", "b"])).toBe(true);
    expect(consentCategoriesChanged(["a"], undefined)).toBe(true);
  });

  it("preserves intentionally disabled connections unless create, restore, or explicit enable", () => {
    expect(
      resolveFinishEnablementIntent({
        currentlyEnabled: false,
        isSessionCreate: true,
        wasEnabledAtEditOpen: false,
        disabledForSecurityEdit: false,
        authenticationVerified: true,
        consentRecorded: true,
        explicitEnableRequested: false,
      }),
    ).toBe("enable-new-connection");
    expect(
      resolveFinishEnablementIntent({
        currentlyEnabled: false,
        isSessionCreate: false,
        wasEnabledAtEditOpen: true,
        disabledForSecurityEdit: true,
        authenticationVerified: true,
        consentRecorded: true,
        explicitEnableRequested: false,
      }),
    ).toBe("restore-after-security-edit");
    expect(
      resolveFinishEnablementIntent({
        currentlyEnabled: false,
        isSessionCreate: false,
        wasEnabledAtEditOpen: false,
        disabledForSecurityEdit: false,
        authenticationVerified: true,
        consentRecorded: true,
        explicitEnableRequested: false,
      }),
    ).toBe("preserve-disabled");
    expect(
      resolveFinishEnablementIntent({
        currentlyEnabled: false,
        isSessionCreate: false,
        wasEnabledAtEditOpen: false,
        disabledForSecurityEdit: false,
        authenticationVerified: true,
        consentRecorded: true,
        explicitEnableRequested: true,
      }),
    ).toBe("enable-explicit-request");
    expect(finishIntentShouldEnable("preserve-disabled")).toBe(false);
    expect(finishIntentShouldEnable("enable-new-connection")).toBe(true);
  });

  it("reconciles cancelled Finish enablement without deleting existing connections", () => {
    expect(
      shouldDeleteAfterCancelledEnable({
        hasSessionCreateOwnership: true,
        setupCompleted: false,
      }),
    ).toBe(true);
    expect(
      shouldDeleteAfterCancelledEnable({
        hasSessionCreateOwnership: false,
        setupCompleted: false,
      }),
    ).toBe(false);
    expect(
      shouldDisableAfterCancelledEnable({
        hasSessionCreateOwnership: false,
        enabledByThisFinish: true,
      }),
    ).toBe(true);
    expect(
      shouldDisableAfterCancelledEnable({
        hasSessionCreateOwnership: true,
        enabledByThisFinish: true,
      }),
    ).toBe(false);
    // Already-enabled connections are NOT enabledByThisFinish — never reverse them.
    expect(
      shouldDisableAfterCancelledEnable({
        hasSessionCreateOwnership: false,
        enabledByThisFinish: false,
      }),
    ).toBe(false);
    expect(
      shouldReconcileCancelledEnablement({
        hasConnection: true,
        setupCompleted: true,
        cancelledOrDisconnected: true,
        studioGuardStale: true,
      }),
    ).toBe(false);
    expect(
      shouldReconcileCancelledEnablement({
        hasConnection: true,
        setupCompleted: false,
        cancelledOrDisconnected: true,
        studioGuardStale: false,
      }),
    ).toBe(true);
    expect(
      shouldReconcileCancelledEnablement({
        hasConnection: true,
        setupCompleted: false,
        cancelledOrDisconnected: false,
        studioGuardStale: false,
      }),
    ).toBe(false);
  });

  it("matches active consent idempotently only for exact scope + authoritative policy/destination/categories", () => {
    const consents = [
      {
        connectionId: "conn-1",
        siteRootKey: "site-a",
        active: true,
        policyVersion: "v1",
        dataCategories: ["mapped-text", "briefs"],
        providerDestinationHost: "127.0.0.1",
      },
      {
        connectionId: "conn-1",
        siteRootKey: "site-b",
        active: true,
        policyVersion: "v1",
        dataCategories: ["mapped-text", "briefs"],
        providerDestinationHost: "127.0.0.1",
      },
      {
        connectionId: "conn-1",
        siteRootKey: "00000000-0000-0000-0000-000000000000",
        active: true,
        policyVersion: "v1",
        dataCategories: ["mapped-text", "briefs"],
        providerDestinationHost: "127.0.0.1",
      },
    ];
    expect(
      matchingActiveConsent({
        consents,
        connectionId: "conn-1",
        siteRootKey: "site-a",
        policyVersion: "v1",
        dataCategories: ["briefs", "mapped-text"],
        destinationHost: "127.0.0.1",
      })?.siteRootKey,
    ).toBe("site-a");
    // Differing categories — not idempotent.
    expect(
      matchingActiveConsent({
        consents,
        connectionId: "conn-1",
        siteRootKey: "site-a",
        policyVersion: "v1",
        dataCategories: ["mapped-text"],
        destinationHost: "127.0.0.1",
      }),
    ).toBeUndefined();
    // Installation-wide must not satisfy a website-specific match.
    expect(
      matchingActiveConsent({
        consents,
        connectionId: "conn-1",
        siteRootKey: "site-z",
        policyVersion: "v1",
        dataCategories: ["briefs", "mapped-text"],
        destinationHost: "127.0.0.1",
      }),
    ).toBeUndefined();
    // No policy loaded — never accept.
    expect(
      matchingActiveConsent({
        consents,
        connectionId: "conn-1",
        siteRootKey: "site-a",
        dataCategories: ["briefs", "mapped-text"],
        destinationHost: "127.0.0.1",
      }),
    ).toBeUndefined();
    // Other website's consent is preserved / not selected.
    expect(
      findExactActiveConsentForScope({
        consents,
        connectionId: "conn-1",
        siteRootKey: "site-a",
      })?.siteRootKey,
    ).toBe("site-a");
    expect(
      canReplaceConsentForRequestedScope({
        existingConsentSiteRootKey: "site-b",
        requestedSiteRootKey: "site-a",
      }),
    ).toBe(false);
  });

  it("resolves consent grant conflicts without destructive revoke-then-grant", () => {
    const installationWide = "00000000-0000-0000-0000-000000000000";
    const siteA = {
      connectionId: "conn-1",
      siteRootKey: "site-a",
      active: true,
      policyVersion: "v1",
      dataCategories: ["mapped-text"],
      providerDestinationHost: "api.example",
    };
    const siteB = {
      ...siteA,
      siteRootKey: "site-b",
      dataCategories: ["mapped-text", "briefs"],
    };
    const iw = {
      ...siteA,
      siteRootKey: installationWide,
      dataCategories: ["mapped-text", "briefs"],
    };

    // Idempotent matching consent.
    expect(
      resolveConsentGrantConflict({
        isRecognizedActiveConsentConflict: true,
        consents: [siteA, siteB, iw],
        connectionId: "conn-1",
        requestedSiteRootKey: "site-a",
        installationWideScope: installationWide,
        policyVersion: "v1",
        dataCategories: ["mapped-text"],
        destinationHost: "api.example",
      }),
    ).toEqual({ kind: "accept-existing", consent: siteA });

    // Existing same-scope consent with different categories — require explicit revoke, do not replace.
    expect(
      resolveConsentGrantConflict({
        isRecognizedActiveConsentConflict: true,
        consents: [siteA, siteB, iw],
        connectionId: "conn-1",
        requestedSiteRootKey: "site-a",
        installationWideScope: installationWide,
        policyVersion: "v1",
        dataCategories: ["mapped-text", "briefs"],
        destinationHost: "api.example",
      }).kind,
    ).toBe("existing-differs");

    // Website grant must not treat installation-wide as replaceable.
    expect(
      resolveConsentGrantConflict({
        isRecognizedActiveConsentConflict: true,
        consents: [iw, siteB],
        connectionId: "conn-1",
        requestedSiteRootKey: "site-a",
        installationWideScope: installationWide,
        policyVersion: "v1",
        dataCategories: ["mapped-text", "briefs"],
        destinationHost: "api.example",
      }),
    ).toEqual({ kind: "installation-wide-not-replaceable", consent: iw });
    expect(
      canReplaceConsentForRequestedScope({
        existingConsentSiteRootKey: installationWide,
        requestedSiteRootKey: "site-a",
      }),
    ).toBe(false);

    // Persisted Site B consent must never be treated as Site A's replaceable row.
    expect(
      canReplaceConsentForRequestedScope({
        existingConsentSiteRootKey: "site-b",
        requestedSiteRootKey: "site-a",
      }),
    ).toBe(false);
    expect(
      resolveConsentGrantConflict({
        isRecognizedActiveConsentConflict: true,
        consents: [siteB],
        connectionId: "conn-1",
        requestedSiteRootKey: "site-a",
        installationWideScope: installationWide,
        policyVersion: "v1",
        dataCategories: ["mapped-text", "briefs"],
        destinationHost: "api.example",
      }).kind,
    ).toBe("no-active-consent-for-scope");

    // Unrelated HTTP 409.
    expect(
      resolveConsentGrantConflict({
        isRecognizedActiveConsentConflict: false,
        consents: [siteA],
        connectionId: "conn-1",
        requestedSiteRootKey: "site-a",
        installationWideScope: installationWide,
        policyVersion: "v1",
        dataCategories: ["mapped-text"],
        destinationHost: "api.example",
      }).kind,
    ).toBe("unrelated-conflict");

    // Replacement-style grant cannot proceed without a loaded policy.
    expect(
      resolveConsentGrantConflict({
        isRecognizedActiveConsentConflict: true,
        consents: [siteA],
        connectionId: "conn-1",
        requestedSiteRootKey: "site-a",
        installationWideScope: installationWide,
        dataCategories: ["mapped-text"],
        destinationHost: "api.example",
      }).kind,
    ).toBe("policy-required");

    // Destination mismatch fails authoritative validation.
    expect(
      consentMatchesAuthoritativeRequirements({
        policyVersion: "v1",
        dataCategories: ["mapped-text"],
        destinationHost: "other.example",
        consent: siteA,
      }),
    ).toBe(false);

    // Missing expected destination host fails closed.
    expect(
      consentMatchesAuthoritativeRequirements({
        policyVersion: "v1",
        dataCategories: ["mapped-text"],
        consent: siteA,
      }),
    ).toBe(false);
    expect(
      consentMatchesAuthoritativeRequirements({
        policyVersion: "v1",
        dataCategories: ["mapped-text"],
        destinationHost: "   ",
        consent: siteA,
      }),
    ).toBe(false);

    // Missing consent destination host fails closed.
    expect(
      consentMatchesAuthoritativeRequirements({
        policyVersion: "v1",
        dataCategories: ["mapped-text"],
        destinationHost: "api.example",
        consent: { ...siteA, providerDestinationHost: undefined },
      }),
    ).toBe(false);
    expect(
      consentMatchesAuthoritativeRequirements({
        policyVersion: "v1",
        dataCategories: ["mapped-text"],
        destinationHost: "api.example",
        consent: { ...siteA, providerDestinationHost: "" },
      }),
    ).toBe(false);

    // Matching destinations still succeed.
    expect(
      consentMatchesAuthoritativeRequirements({
        policyVersion: "v1",
        dataCategories: ["mapped-text"],
        destinationHost: "api.example",
        consent: siteA,
      }),
    ).toBe(true);

    // Other websites' consent rows stay untouched by exact-scope lookup.
    expect(
      findExactActiveConsentForScope({
        consents: [siteA, siteB, iw],
        connectionId: "conn-1",
        siteRootKey: "site-a",
      }),
    ).toEqual(siteA);
  });

  it("recognises only active-consent-already-exists 409 bodies", () => {
    expect(
      isActiveConsentAlreadyExistsConflict({
        status: 409,
        body: "An active consent already exists for this connection and site. Revoke it before recording a new one.",
      }),
    ).toBe(true);
    expect(
      isActiveConsentAlreadyExistsConflict({
        status: 409,
        validationMessage: "The consent was changed by another user or is no longer active.",
      }),
    ).toBe(false);
    expect(
      isActiveConsentAlreadyExistsConflict({
        status: 500,
        body: "An active consent already exists for this connection and site.",
      }),
    ).toBe(false);
  });

  it("aborts consent conflict resolution when cancelled or the Studio website switches", () => {
    expect(
      shouldAbortConsentMutation({
        cancelledOrDisconnected: true,
        parentStudioStillCurrent: true,
      }),
    ).toBe(true);
    expect(
      shouldAbortConsentMutation({
        cancelledOrDisconnected: false,
        parentStudioStillCurrent: false,
      }),
    ).toBe(true);
    expect(
      shouldAbortConsentMutation({
        cancelledOrDisconnected: false,
        parentStudioStillCurrent: true,
      }),
    ).toBe(false);

    // Abort gate runs around conflict resolution; resolution itself never mutates other sites.
    const installationWide = "00000000-0000-0000-0000-000000000000";
    const siteB = {
      connectionId: "conn-1",
      siteRootKey: "site-b",
      active: true,
      policyVersion: "v1",
      dataCategories: ["mapped-text"],
      providerDestinationHost: "api.example",
    };
    const resolution = resolveConsentGrantConflict({
      isRecognizedActiveConsentConflict: true,
      consents: [siteB],
      connectionId: "conn-1",
      requestedSiteRootKey: "site-a",
      installationWideScope: installationWide,
      policyVersion: "v1",
      dataCategories: ["mapped-text"],
      destinationHost: "api.example",
    });
    expect(resolution.kind).toBe("no-active-consent-for-scope");
    expect(siteB.active).toBe(true);
  });
});
