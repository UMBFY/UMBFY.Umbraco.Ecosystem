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
});