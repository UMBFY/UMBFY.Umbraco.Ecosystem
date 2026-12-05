import { describe, expect, it } from "vitest";
import type { AiConnectionView, AiConsentView } from "../../api/content-studio-ai-connections.api.js";
import type { SemanticMappingView } from "../../api/content-studio-mappings.api.js";
import {
  countInvalidMappings,
  countWriteEligibleMappings,
  hasActiveConsentForConnectionSite,
  isAiConnectionOperationallyReady,
  isCredentialReady,
  pickEligibleConnection,
  selectEligibleConnectionsForSite,
  STUDIO_EMPTY_GUID,
} from "./studio-ai-eligibility.js";

function connection(partial: Partial<AiConnectionView> & { id: string }): AiConnectionView {
  return {
    providerId: "umbfy.test",
    providerInstalled: true,
    displayName: partial.id,
    enabled: true,
    endpointHost: "api.example",
    endpointBaseUrl: "https://api.example",
    modelId: "m1",
    authenticationMode: "ApiKeyHeader",
    settings: {},
    credentialState: "Configured",
    status: "Available",
    siteScopeKey: STUDIO_EMPTY_GUID,
    revision: 1,
    createdUtc: "",
    createdBy: "",
    updatedUtc: "",
    updatedBy: "",
    ...partial,
  };
}

describe("selectEligibleConnectionsForSite", () => {
  it("requires Available status — enabled+installed alone is insufficient", () => {
    const rows = [
      connection({ id: "a", enabled: true, providerInstalled: true, status: "UnavailableCredentialMissing" }),
      connection({ id: "b", enabled: true, providerInstalled: true, status: "Available", siteScopeKey: "site-a" }),
    ];
    expect(selectEligibleConnectionsForSite(rows, "site-a").map((c) => c.id)).toEqual(["b"]);
    expect(isAiConnectionOperationallyReady(rows, "site-a")).toBe(true);
    expect(isAiConnectionOperationallyReady([rows[0]!], "site-a")).toBe(false);
  });

  it("scopes site-specific connections and includes installation-wide", () => {
    const rows = [
      connection({ id: "global", siteScopeKey: STUDIO_EMPTY_GUID }),
      connection({ id: "other", siteScopeKey: "site-b" }),
      connection({ id: "match", siteScopeKey: "site-a" }),
    ];
    expect(selectEligibleConnectionsForSite(rows, "site-a").map((c) => c.id)).toEqual(["global", "match"]);
  });
});

describe("isCredentialReady", () => {
  it("accepts Configured and NotRequired only", () => {
    expect(isCredentialReady(connection({ id: "1", credentialState: "Configured" }))).toBe(true);
    expect(isCredentialReady(connection({ id: "2", credentialState: "NotRequired" }))).toBe(true);
    expect(isCredentialReady(connection({ id: "3", credentialState: "NotConfigured" }))).toBe(false);
    expect(isCredentialReady(connection({ id: "4", credentialState: "Unreadable" }))).toBe(false);
  });
});

describe("hasActiveConsentForConnectionSite", () => {
  const consents: AiConsentView[] = [
    {
      id: "c1",
      connectionId: "conn-a",
      siteRootKey: "site-a",
      providerDestinationHost: "api.example",
      dataCategories: [],
      policyVersion: "v1",
      acknowledgedBy: "u",
      acknowledgedUtc: "",
      active: true,
      revoked: false,
      revision: 1,
    },
    {
      id: "c2",
      connectionId: "conn-b",
      siteRootKey: "site-a",
      providerDestinationHost: "api.example",
      dataCategories: [],
      policyVersion: "v1",
      acknowledgedBy: "u",
      acknowledgedUtc: "",
      active: true,
      revoked: false,
      revision: 1,
    },
  ];

  it("matches consent to the correct connection and website", () => {
    expect(hasActiveConsentForConnectionSite(consents, "conn-a", "site-a")).toBe(true);
    expect(hasActiveConsentForConnectionSite(consents, "conn-a", "site-b")).toBe(false);
  });

  it("does not accept consent belonging to another connection", () => {
    expect(hasActiveConsentForConnectionSite(consents, "conn-a", "site-a")).toBe(true);
    expect(hasActiveConsentForConnectionSite(consents, "conn-missing", "site-a")).toBe(false);
  });

  it("pickEligibleConnection returns the first operational eligible row", () => {
    const rows = [
      connection({ id: "bad", status: "Disabled" }),
      connection({ id: "good", siteScopeKey: "site-a" }),
    ];
    expect(pickEligibleConnection(rows, "site-a")?.id).toBe("good");
  });
});

describe("mapping counters", () => {
  it("counts only write-eligible confirmed mappings", () => {
    const mappings = [
      { isWriteEligible: true, confidence: "explicit", status: "Valid" },
      { isWriteEligible: false, confidence: "suggested", status: "Valid" },
      { isWriteEligible: false, confidence: "explicit", status: "Broken" },
    ] as SemanticMappingView[];
    expect(countWriteEligibleMappings(mappings)).toBe(1);
    expect(countInvalidMappings(mappings)).toBe(1);
  });
});
