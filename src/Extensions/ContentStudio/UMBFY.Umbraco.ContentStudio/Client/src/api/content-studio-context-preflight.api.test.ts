import { describe, expect, it, vi } from "vitest";
import { postContextPreflight } from "./content-studio-workspace.api.js";

describe("context intelligence preflight api", () => {
  it("posts exclusions objective and consent-oriented preflight fields", async () => {
    const excluded = "cccccccc-cccc-cccc-cccc-cccccccc0001";
    const body = {
      businessContextAvailable: true,
      businessContextRequested: true,
      siteRootKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001",
      culture: "en-US",
      brandGuidelinesIncluded: true,
      selectedKnowledge: [],
      transmittedKnowledge: [{ sourceId: excluded, itemId: excluded, semanticRole: "pageHeading", contentFingerprint: "fp" }],
      availableKnowledge: [],
      excludedSources: [{ id: excluded, reason: "excluded-by-request" }],
      generationObjective: "improve-existing",
      dataTransmissionCategories: ["mapped-text-fields", "business-knowledge-text"],
      consentRecorded: true,
      consentIncludesBusinessKnowledge: true,
      requiresConsentAcknowledgement: false,
      estimatedContextChars: 120,
      estimatedTokens: 30,
      warnings: ["stale-knowledge-proxy"],
    };
    const fetchImpl = vi.fn(async (_url: string, init?: RequestInit) => {
      const request = JSON.parse(String(init?.body));
      expect(request.includeBusinessContext).toBe(true);
      expect(request.generationObjective).toBe("improve-seo-title");
      expect(request.excludedKnowledgeSourceIds).toEqual([excluded]);
      return new Response(JSON.stringify(body), { status: 200 });
    });
    const view = await postContextPreflight(
      async () => ({ token: async () => "t" }),
      {
        siteRootKey: body.siteRootKey,
        contentKey: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0001",
        culture: "en-US",
        providerConnectionId: "dddddddd-dddd-dddd-dddd-dddddddddd01",
        generationObjective: "improve-seo-title",
        includeBusinessContext: true,
        excludedKnowledgeSourceIds: [excluded],
      },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(view.transmittedKnowledge?.length).toBe(1);
    expect(view.dataTransmissionCategories).toContain("business-knowledge-text");
    expect(view.warnings?.length).toBe(1);
  });

  it("surfaces excluded sources separately from transmitted knowledge for stale UX", async () => {
    const excluded = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0002";
    const transmitted = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0002";
    const body = {
      businessContextAvailable: true,
      businessContextRequested: true,
      siteRootKey: "cccccccc-cccc-cccc-cccc-cccccccc0001",
      culture: "en-US",
      brandGuidelinesIncluded: false,
      selectedKnowledge: [{ sourceId: excluded, itemId: transmitted, semanticRole: "pageHeading", contentFingerprint: "fp" }],
      transmittedKnowledge: [{ sourceId: excluded, itemId: transmitted, semanticRole: "pageHeading", contentFingerprint: "fp" }],
      availableKnowledge: [],
      excludedSources: [{ id: excluded, reason: "culture-mismatch" }],
      generationObjective: "improve-existing",
      dataTransmissionCategories: ["mapped-text-fields"],
      consentRecorded: true,
      consentIncludesBusinessKnowledge: true,
      requiresConsentAcknowledgement: false,
      estimatedContextChars: 0,
      estimatedTokens: 0,
      warnings: ["knowledge-stale"],
      blockers: [],
    };
    const fetchImpl = vi.fn(async () => new Response(JSON.stringify(body), { status: 200 }));
    const view = await postContextPreflight(
      async () => ({ token: async () => "t" }),
      {
        siteRootKey: body.siteRootKey,
        contentKey: "dddddddd-dddd-dddd-dddd-dddddddddd01",
        culture: "en-US",
        providerConnectionId: "eeeeeeee-eeee-eeee-eeee-eeeeeeee0001",
        includeBusinessContext: true,
        excludedKnowledgeSourceIds: [excluded],
      },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(view.excludedSources[0]?.reason).toBe("culture-mismatch");
    expect(view.warnings).toContain("knowledge-stale");
    expect(view.transmittedKnowledge?.[0]?.itemId).toBe(transmitted);
  });
});