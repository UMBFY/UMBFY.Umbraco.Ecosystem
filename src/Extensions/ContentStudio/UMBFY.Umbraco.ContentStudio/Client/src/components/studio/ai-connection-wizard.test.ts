import { describe, expect, it } from "vitest";
import {
  AI_CONNECTION_WIZARD_STEPS,
  captureWizardScope,
  chatgptAccountAuthorizationOption,
  defaultAuthenticationMode,
  defaultEndpointForProvider,
  evaluateConnectionReadiness,
  isWizardScopeCurrent,
  modelLooksStructuredCapable,
  nextWizardStep,
  OPENAI_OFFICIAL_BASE_URL,
  OPENAI_PROVIDER_ID,
  previousWizardStep,
  sanitizeProviderMessage,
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

  it("captures and validates wizard website/generation scope", () => {
    const captured = captureWizardScope({ siteRootKey: "site-a", generation: 3 });
    expect(captured).toEqual({ siteRootKey: "site-a", generation: 3 });
    expect(isWizardScopeCurrent(captured!, { siteRootKey: "site-a", generation: 3 })).toBe(true);
    expect(isWizardScopeCurrent(captured!, { siteRootKey: "site-b", generation: 4 })).toBe(false);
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
  });
});
