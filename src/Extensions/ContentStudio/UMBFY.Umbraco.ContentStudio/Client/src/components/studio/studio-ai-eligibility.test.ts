import { describe, expect, it } from "vitest";
import type { AiConnectionView, AiConsentView } from "../../api/content-studio-ai-connections.api.js";
import type { SemanticMappingView } from "../../api/content-studio-mappings.api.js";
import {
  consentCoversCategories,
  countInvalidMappings,
  countWriteEligibleMappings,
  hasActiveConsentForConnectionSite,
  hasOperationalConsentForAnyEligibleConnection,
  isAiConnectionConfigured,
  isAiConnectionOperationallyReady,
  isCredentialReady,
  listOperationalConnections,
  normalizeBusinessProfileStatus,
  ONBOARDING_CONSENT_CATEGORIES_BASELINE,
  selectEligibleConnectionsForSite,
  selectRelevantDocumentTypeKeys,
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

function consent(partial: Partial<AiConsentView> & { id: string; connectionId: string }): AiConsentView {
  return {
    siteRootKey: "site-a",
    providerDestinationHost: "api.example",
    dataCategories: [...ONBOARDING_CONSENT_CATEGORIES_BASELINE],
    policyVersion: "v1",
    acknowledgedBy: "u",
    acknowledgedUtc: "",
    active: true,
    revoked: false,
    revision: 1,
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
    expect(isAiConnectionConfigured([rows[0]!], "site-a")).toBe(true);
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
    consent({ id: "c1", connectionId: "conn-a", siteRootKey: "site-a" }),
    consent({ id: "c2", connectionId: "conn-b", siteRootKey: "site-a" }),
  ];

  it("matches consent to the correct connection and website", () => {
    expect(hasActiveConsentForConnectionSite(consents, "conn-a", "site-a")).toBe(true);
    expect(hasActiveConsentForConnectionSite(consents, "conn-a", "site-b")).toBe(false);
  });

  it("does not accept consent belonging to another connection", () => {
    expect(hasActiveConsentForConnectionSite(consents, "conn-a", "site-a")).toBe(true);
    expect(hasActiveConsentForConnectionSite(consents, "conn-missing", "site-a")).toBe(false);
  });
});

describe("multiple eligible connections and operation categories", () => {
  it("accepts consent on a later operational connection when the first lacks categories", () => {
    const rows = [
      connection({ id: "first", siteScopeKey: "site-a" }),
      connection({ id: "second", siteScopeKey: "site-a" }),
    ];
    const consents = [
      consent({
        id: "c-first",
        connectionId: "first",
        dataCategories: ["brief-text"],
      }),
      consent({
        id: "c-second",
        connectionId: "second",
        dataCategories: [...ONBOARDING_CONSENT_CATEGORIES_BASELINE],
      }),
    ];
    expect(listOperationalConnections(rows, "site-a").map((c) => c.id)).toEqual(["first", "second"]);
    expect(hasOperationalConsentForAnyEligibleConnection(rows, consents, "site-a")).toBe(true);
    expect(
      hasOperationalConsentForAnyEligibleConnection(rows, [consents[0]!], "site-a", ONBOARDING_CONSENT_CATEGORIES_BASELINE),
    ).toBe(false);
  });

  it("rejects operation-specific consent that omits required categories", () => {
    const rows = [connection({ id: "only", siteScopeKey: "site-a" })];
    const consents = [
      consent({
        id: "partial",
        connectionId: "only",
        dataCategories: ["mapped-text-fields"],
      }),
    ];
    expect(consentCoversCategories(consents[0]!, ONBOARDING_CONSENT_CATEGORIES_BASELINE)).toBe(false);
    expect(hasOperationalConsentForAnyEligibleConnection(rows, consents, "site-a")).toBe(false);
  });
});

describe("mapping counters and relevant document types", () => {
  it("counts only write-eligible confirmed mappings", () => {
    const mappings = [
      { isWriteEligible: true, confidence: "explicit", status: "Valid" },
      { isWriteEligible: false, confidence: "suggested", status: "Valid" },
      { isWriteEligible: false, confidence: "explicit", status: "Broken" },
    ] as SemanticMappingView[];
    expect(countWriteEligibleMappings(mappings)).toBe(1);
    expect(countInvalidMappings(mappings)).toBe(1);
  });

  it("selects relevant document types beyond schema[0] and bounds the set", () => {
    const schema = [
      { key: "type-a", alias: "home" },
      { key: "type-b", alias: "article" },
      { key: "type-c", alias: "landing" },
    ];
    const selected = selectRelevantDocumentTypeKeys({
      schemaDocumentTypes: schema,
      inventoryAliases: ["article", "landing", "article", "unknown"],
      limit: 2,
    });
    expect(selected.keys).toEqual(["type-b", "type-c"]);
    expect(selected.keys[0]).not.toBe("type-a");
    expect(selected.truncated).toBe(false);
    expect(selected.unresolvedAliases).toEqual(["unknown"]);

    const truncated = selectRelevantDocumentTypeKeys({
      schemaDocumentTypes: schema,
      inventoryAliases: ["home", "article", "landing"],
      limit: 2,
    });
    expect(truncated.keys).toHaveLength(2);
    expect(truncated.truncated).toBe(true);
  });
});

describe("normalizeBusinessProfileStatus", () => {
  it("distinguishes Draft Active Archived and missing", () => {
    expect(normalizeBusinessProfileStatus("Draft")).toBe("Draft");
    expect(normalizeBusinessProfileStatus("Active")).toBe("Active");
    expect(normalizeBusinessProfileStatus("Archived")).toBe("Archived");
    expect(normalizeBusinessProfileStatus(undefined)).toBe("missing");
  });
});
