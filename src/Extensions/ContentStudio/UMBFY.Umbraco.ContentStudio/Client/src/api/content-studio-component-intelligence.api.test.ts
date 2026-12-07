import { describe, expect, it, vi } from "vitest";
import {
  fetchComponentIntelligenceCatalogue,
  fetchComponentIntelligenceEntry,
  fetchScopedComponentIntelligence,
  purposeMatchLabel,
} from "./content-studio-component-intelligence.api.js";
import { CONTENT_STUDIO_COMPONENT_INTELLIGENCE_PATH } from "../constants.js";

describe("component intelligence API", () => {
  it("loads the catalogue from the management API", async () => {
    const body = {
      schemaFingerprint: "abc",
      generatedUtc: "2026-12-06T00:00:00Z",
      cultures: ["en"],
      documentTypes: [],
      elementTypes: [],
      blockEditors: [],
      coverage: {
        documentTypeCount: 0,
        elementTypeCount: 0,
        blockEditorCount: 0,
        readyCount: 0,
        partialCount: 0,
        notReadyCount: 0,
      },
    };
    const fetchImpl = vi.fn(async () => new Response(JSON.stringify(body), { status: 200 }));
    await expect(
      fetchComponentIntelligenceCatalogue(async () => ({ token: async () => "t" }), undefined, fetchImpl),
    ).resolves.toEqual(body);
    expect(fetchImpl).toHaveBeenCalledWith(
      expect.stringContaining(CONTENT_STUDIO_COMPONENT_INTELLIGENCE_PATH),
      expect.any(Object),
    );
  });

  it("loads a single entry", async () => {
    const key = "11111111-1111-1111-1111-111111111111";
    const entry = {
      key,
      alias: "acmeFaq",
      name: "FAQ",
      isElement: true,
      allowedAsRoot: false,
      properties: [],
      purpose: {
        purposeId: "faq",
        displayName: "FAQ",
        explanation: "test",
        confidence: 0.8,
        matchStrength: "strong-match",
        alternatePurposeIds: [],
      },
      generationReadiness: "ready",
      readinessNotes: [],
      readiness: {
        overall: "ready",
        textGeneration: "ready",
        mandatoryProperties: "ready",
        settings: "not-applicable",
        references: "not-applicable",
        nestedComposition: "not-applicable",
        validationConstraints: "ready",
        placementCompatibility: "not-applicable",
        blocksAutomaticComposition: false,
        reasons: [],
        requiredEditorActions: [],
      },
      placement: [],
      dependencies: [],
    };
    const fetchImpl = vi.fn(async () => new Response(JSON.stringify(entry), { status: 200 }));
    await expect(
      fetchComponentIntelligenceEntry(key, async () => ({ token: async () => "t" }), undefined, fetchImpl),
    ).resolves.toEqual(entry);
  });

  it("loads scoped catalogue with site and property query", async () => {
    const body = {
      schemaFingerprint: "abc",
      generatedUtc: "2026-12-06T00:00:00Z",
      siteRootKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
      culture: "en-US",
      allowedChildDocumentTypes: [],
      compositionProperties: [],
      allowedComponents: [],
      blockEditors: [],
      coverage: {
        documentTypeCount: 0,
        elementTypeCount: 0,
        blockEditorCount: 0,
        readyCount: 0,
        partialCount: 0,
        notReadyCount: 0,
      },
    };
    const fetchImpl = vi.fn(async () => new Response(JSON.stringify(body), { status: 200 }));
    await expect(
      fetchScopedComponentIntelligence(
        {
          siteRootKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
          culture: "en-US",
          targetDocumentTypeKey: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
        },
        async () => ({ token: async () => "t" }),
        undefined,
        fetchImpl,
      ),
    ).resolves.toEqual(body);
    expect(fetchImpl).toHaveBeenCalledWith(
      expect.stringContaining(`${CONTENT_STUDIO_COMPONENT_INTELLIGENCE_PATH}/scoped`),
      expect.any(Object),
    );
    expect(purposeMatchLabel("strong-match")).toBe("Strong Match");
  });
});
