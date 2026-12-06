import { describe, expect, it } from "vitest";
import {
  AI_CONNECTION_WIZARD_STEPS,
  captureStudioSelection,
  chatgptAccountAuthorizationOption,
  claimCreatedConnectionOwnership,
  defaultAuthenticationMode,
  defaultEndpointForProvider,
  evaluateConnectionReadiness,
  isMetadataOnlyConnectionChange,
  isSecuritySensitiveConnectionChange,
  isStudioSelectionCurrent,
  modelLooksStructuredCapable,
  nextWizardStep,
  OPENAI_OFFICIAL_BASE_URL,
  OPENAI_PROVIDER_ID,
  previousWizardStep,
  sanitizeProviderMessage,
  settingsRecordChanged,
  shouldCleanupCreatedConnection,
  shouldDisableBeforeSecurityEdit,
  shouldInvalidateConsent,
  shouldRestoreEnablementOnFinish,
  usesSimplifiedCredentialForm,
} from "./ai-connection-wizard.js";

describe("ai-connection-wizard helpers", () => {
  it("defaults OpenAI to the official endpoint and API key mode", () => {
    expect(usesSimplifiedCredentialForm(OPENAI_PROVIDER_ID)).toBe(true);
    expect(defaultEndpointForProvider(OPENAI_PROVIDER_ID)).toBe(OPENAI_OFFICIAL_BASE_URL);
    expect(defaultAuthenticationMode(OPENAI_PROVIDER_ID, ["BearerToken", "ApiKeyHeader"])).toBe("ApiKeyHeader");
  });

  it("walks wizard steps forward and back", () => {
    expect(AI_CONNECTION_WIZARD_STEPS[0]).toBe("provider");
    expect(nextWizardStep("provider")).toBe("credentials");
    expect(nextWizardStep("review")).toBeUndefined();
    expect(previousWizardStep("credentials")).toBe("provider");
    expect(previousWizardStep("provider")).toBeUndefined();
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

  it("detects structured-output capability tags", () => {
    expect(modelLooksStructuredCapable(["text", "json_schema"])).toBe(true);
    expect(modelLooksStructuredCapable(["embedding"])).toBe(false);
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
  });
});
