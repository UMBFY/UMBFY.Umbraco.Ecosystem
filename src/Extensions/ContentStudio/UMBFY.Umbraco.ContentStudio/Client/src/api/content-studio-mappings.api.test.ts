import { describe, expect, it, vi } from "vitest";
import {
  applyImportMappings,
  createMapping,
  deleteMapping,
  exportMappings,
  fetchAiMappingRun,
  fetchAiMappingStatus,
  fetchEffectiveMappings,
  fetchMappingSuggestions,
  isBulkPromotableSuggestion,
  isOwnMapping,
  mappingSetBy,
  needsCheck,
  needsChoice,
  previewImportMappings,
  promoteSuggestion,
  promoteSuggestionsBulk,
  reconfirmMapping,
  startAiMapping,
  type SemanticMappingView,
} from "./content-studio-mappings.api.js";
import { ContentStudioRequestError, type ContentStudioAuthConfig } from "./content-studio-http.js";

function config(): () => Promise<ContentStudioAuthConfig> {
  return async () => ({ base: "https://site.test", token: async () => "tok", credentials: "same-origin" });
}

describe("content studio mappings API clients", () => {
  it("GETs effective mappings with content type and site filters", async () => {
    const body = { contentTypeKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", mappings: [], driftCount: 0 };
    const fetchImpl = vi.fn<typeof fetch>(async () => new Response(JSON.stringify(body), { status: 200 }));

    await expect(
      fetchEffectiveMappings(
        config(),
        "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
        "00000000-0000-0000-0000-000000000000",
        "en-GB",
        undefined,
        fetchImpl,
      ),
    ).resolves.toEqual(body);

    const url = String(fetchImpl.mock.calls[0][0]);
    expect(url).toContain("/umbraco/management/api/v1/umbfy/content-studio/mappings/effective?");
    expect(url).toContain("contentTypeKey=aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    expect(url).toContain("culture=en-GB");
    expect(fetchImpl.mock.calls[0][1]).toMatchObject({ method: "GET" });
  });

  it("GETs suggestions with site, culture and includeAlreadyDecided", async () => {
    const fetchImpl = vi.fn<typeof fetch>(async () => new Response("[]", { status: 200 }));
    await fetchMappingSuggestions(
      config(),
      "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
      {
        siteRootKey: "00000000-0000-0000-0000-000000000000",
        culture: "en-GB",
        includeAlreadyDecided: false,
      },
      undefined,
      fetchImpl,
    );
    const url = String(fetchImpl.mock.calls[0][0]);
    expect(url).toContain("/mappings/suggestions?");
    expect(url).toContain("contentTypeKey=aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    expect(url).toContain("siteRootKey=00000000-0000-0000-0000-000000000000");
    expect(url).toContain("culture=en-GB");
    expect(url).toContain("includeAlreadyDecided=false");
  });

  it("POSTs create, promote and promote/bulk payloads", async () => {
    const created = { id: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb", role: "seoTitle", revision: 1 };
    const bulk = { created: [created], skipped: [], failures: [] };
    const fetchImpl = vi.fn<typeof fetch>(async (input) => {
      if (String(input).includes("/promote/bulk")) {
        return new Response(JSON.stringify(bulk), { status: 200 });
      }
      return new Response(JSON.stringify(created), { status: 201 });
    });
    const request = {
      siteRootKey: "00000000-0000-0000-0000-000000000000",
      scopeKind: "DocumentType",
      contentTypeKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
      role: "seoTitle",
      disposition: "Property",
      propertyAlias: "metaTitle",
    };

    await expect(createMapping(config(), request, undefined, fetchImpl)).resolves.toEqual(created);
    expect(fetchImpl.mock.calls[0][1]).toMatchObject({ method: "POST" });
    expect(String(fetchImpl.mock.calls[0][0])).toContain("/mappings");

    await promoteSuggestion(config(), request, undefined, fetchImpl);
    expect(String(fetchImpl.mock.calls[1][0])).toContain("/mappings/promote");

    await expect(promoteSuggestionsBulk(config(), { items: [request] }, undefined, fetchImpl)).resolves.toEqual(bulk);
    expect(String(fetchImpl.mock.calls[2][0])).toContain("/mappings/promote/bulk");
  });

  it("DELETEs with expectedRevision and POSTs reconfirm", async () => {
    const fetchImpl = vi.fn<typeof fetch>(async (input) => {
      if (String(input).includes("reconfirm")) {
        return new Response(JSON.stringify({ id: "id", revision: 2 }), { status: 200 });
      }
      return new Response(null, { status: 204 });
    });

    await deleteMapping(config(), "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb", 3, undefined, fetchImpl);
    expect(String(fetchImpl.mock.calls[0][0])).toContain("expectedRevision=3");
    expect(fetchImpl.mock.calls[0][1]).toMatchObject({ method: "DELETE" });

    await reconfirmMapping(config(), "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb", 1, undefined, fetchImpl);
    expect(String(fetchImpl.mock.calls[1][0])).toContain("/reconfirm?");
    expect(fetchImpl.mock.calls[1][1]).toMatchObject({ method: "POST" });
  });

  it("exports and previews/applies import documents", async () => {
    const document = { schemaVersion: "content-studio-semantic-mapping-v1", exportedUtc: "2026-01-01", mappings: [], guidance: [] };
    const fetchImpl = vi.fn<typeof fetch>(async (input) => {
      const url = String(input);
      if (url.includes("import/preview")) {
        return new Response(JSON.stringify({ acceptedCount: 1, rejectedCount: 0, issues: [], acceptedMappings: [], acceptedGuidance: [] }), {
          status: 200,
        });
      }
      if (url.includes("import/apply")) {
        return new Response(JSON.stringify({ createdMappings: 1, createdGuidance: 0, issues: [] }), { status: 200 });
      }
      return new Response(JSON.stringify(document), { status: 200 });
    });

    await expect(exportMappings(config(), undefined, undefined, fetchImpl)).resolves.toEqual(document);
    await expect(previewImportMappings(config(), document, undefined, fetchImpl)).resolves.toMatchObject({
      acceptedCount: 1,
    });
    await expect(applyImportMappings(config(), document, undefined, fetchImpl)).resolves.toMatchObject({
      createdMappings: 1,
    });
  });

  it("surfaces HTTP failures as ContentStudioRequestError", async () => {
    const fetchImpl = vi.fn<typeof fetch>(async () => new Response("no", { status: 403 }));
    await expect(fetchEffectiveMappings(config(), "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", undefined, undefined, undefined, fetchImpl)).rejects.toBeInstanceOf(
      ContentStudioRequestError,
    );
  });

  it("marks only undecided write-compatible suggestions as bulk-promotable", () => {
    expect(
      isBulkPromotableSuggestion({
        role: "seoTitle",
        propertyAlias: "metaTitle",
        reason: "alias",
        confidence: "strong",
        strength: "strong",
        generationWriteCompatible: true,
        alreadyDecided: false,
      }),
    ).toBe(true);
    expect(
      isBulkPromotableSuggestion({
        role: "seoTitle",
        propertyAlias: "metaTitle",
        reason: "alias",
        confidence: "strong",
        alreadyDecided: true,
      }),
    ).toBe(false);
    expect(
      isBulkPromotableSuggestion({
        role: "robots",
        propertyAlias: "robots",
        reason: "alias",
        confidence: "moderate",
        generationWriteCompatible: false,
      }),
    ).toBe(false);
    expect(
      isBulkPromotableSuggestion({
        role: "seoTitle",
        propertyAlias: "metaTitle",
        reason: "alias",
        confidence: "ambiguous",
        strength: "ambiguous",
        generationWriteCompatible: true,
        alreadyDecided: false,
      }),
    ).toBe(false);
  });

  const mapping = (values: Partial<SemanticMappingView>) =>
    ({ role: "seoTitle", confidence: "explicit", revision: 1, status: "Valid", ...values }) as SemanticMappingView;

  it("says who decided what a field is for", () => {
    expect(
      ["explicit", "explicitNone", "automatic", "compositionInherited", "suggested", "unmapped", "ambiguous"].map(
        (confidence) => mappingSetBy(mapping({ confidence })),
      ),
    ).toEqual(["you", "none", "automatic", "shared", "open", "open", "open"]);
    expect(mappingSetBy(mapping({ source: "Ai" }))).toBe("ai");
  });

  it("never treats a composition's mapping, or an automatic one, as stored on this type", () => {
    expect(isOwnMapping(mapping({}))).toBe(true);
    expect(isOwnMapping(mapping({ confidence: "compositionInherited", isInherited: true }))).toBe(false);
    expect(isOwnMapping(mapping({ confidence: "automatic", revision: 0 }))).toBe(false);
  });

  it("asks a person only about what nothing else settled", () => {
    const suggestion = { role: "seoTitle", propertyAlias: "metaTitle", reason: "alias", confidence: "strong" };
    expect(needsChoice(suggestion, [mapping({ confidence: "automatic" })])).toBe(false);
    expect(needsChoice(suggestion, [mapping({ confidence: "compositionInherited" })])).toBe(false);
    expect(needsChoice(suggestion, [mapping({ confidence: "suggested" })])).toBe(true);
    expect(needsChoice({ ...suggestion, alreadyDecided: true }, [mapping({ confidence: "explicit" })])).toBe(false);
  });

  it("asks AI about one type, or about all when no type is given", async () => {
    const fetchImpl = vi.fn<typeof fetch>(async () => new Response(JSON.stringify({ jobId: "j" }), { status: 202 }));
    await fetchAiMappingStatus(config(), "t", undefined, fetchImpl);
    await fetchAiMappingStatus(config(), undefined, undefined, fetchImpl);
    await startAiMapping(config(), undefined, "r", undefined, fetchImpl);
    await fetchAiMappingRun(config(), "j", undefined, fetchImpl);
    expect(fetchImpl.mock.calls.map(([url]) => String(url).split("/mappings/ai")[1])).toEqual(["?contentTypeKey=t", "", "", "/j"]);
    expect(JSON.parse(String(fetchImpl.mock.calls[2][1]?.body))).toEqual({ contentTypeKey: null, requestId: "r" });
  });

  it("points out a field that changed after it was chosen", () => {
    expect(["Valid", "", "NeedsReview", "Broken", "Ambiguous"].map((status) => needsCheck(mapping({ status })))).toEqual([
      false, false, true, true, true,
    ]);
  });
});
