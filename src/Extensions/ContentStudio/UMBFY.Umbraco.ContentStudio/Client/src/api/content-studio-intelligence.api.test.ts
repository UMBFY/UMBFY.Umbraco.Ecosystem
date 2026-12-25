import { describe, expect, it, vi } from "vitest";
import {
  fetchContentStudioInventory,
  fetchContentStudioOverview,
  fetchContentStudioSchema,
} from "./content-studio-intelligence.api.js";
import type { ContentStudioAuthConfig } from "./content-studio-http.js";

function config(): () => Promise<ContentStudioAuthConfig> {
  return async () => ({ base: "https://site.test", token: async () => "tok", credentials: "same-origin" });
}

describe("content studio intelligence API clients", () => {
  it("GETs overview", async () => {
    const body = {
      packageId: "UMBFY.Umbraco.ContentStudio",
      name: "Content Studio",
      version: "0.3.0",
      schemaFingerprint: "abc",
      documentTypeCount: 1,
      elementTypeCount: 2,
      blockEditorCount: 0,
      inventoryTotal: 3,
      inventoryTruncated: false,
      coverage: { propertyCount: 4, supportedCount: 3, unsupportedCount: 1, unknownCount: 0 },
      cultures: ["en-US"],
    };
    const fetchImpl = vi.fn<typeof fetch>(async () => new Response(JSON.stringify(body), { status: 200 }));

    await expect(fetchContentStudioOverview(config(), undefined, fetchImpl)).resolves.toEqual(body);
    expect(fetchImpl.mock.calls[0][0]).toBe(
      "https://site.test/umbraco/management/api/v1/umbfy/content-studio/overview",
    );
  });

  it("passes the assessment scope and exposes the optional health summary", async () => {
    const body = {
      packageId: "UMBFY.Umbraco.ContentStudio",
      name: "Content Studio",
      version: "0.3.0",
      schemaFingerprint: "abc",
      documentTypeCount: 1,
      elementTypeCount: 0,
      blockEditorCount: 0,
      inventoryTotal: 0,
      inventoryTruncated: false,
      coverage: { propertyCount: 0, supportedCount: 0, unsupportedCount: 0, unknownCount: 0 },
      cultures: [],
      health: {
        scoringPolicyVersion: "content-health-v1-provisional",
        assessmentScope: "published",
        schemaFingerprint: "abc",
        assessedCount: 0,
        scannedCount: 0,
        truncated: false,
        pagesNeedingImprovement: 0,
        highPriorityFindingCount: 0,
        averageOverallScore: null,
        averageContentQualityScore: null,
        averageSeoReadinessScore: null,
        averageAccessibilityMediaScore: null,
        averageStructureTrustScore: null,
        averageCoverageRatio: 0,
        insufficientEvidence: true,
        topFindings: [],
        recommendedActions: [],
        elapsedMilliseconds: 1,
      },
    };
    const fetchImpl = vi.fn<typeof fetch>(async () => new Response(JSON.stringify(body), { status: 200 }));

    const overview = await fetchContentStudioOverview(config(), undefined, fetchImpl, undefined, "published");

    expect(overview.health?.insufficientEvidence).toBe(true);
    expect(String(fetchImpl.mock.calls[0][0])).toContain("assessmentScope=published");
  });

  it("GETs schema", async () => {
    const body = {
      fingerprint: "fp",
      generatedUtc: "2026-01-01T00:00:00Z",
      cultures: [],
      documentTypes: [],
      elementTypes: [],
      blockEditors: [],
      coverage: { propertyCount: 0, supportedCount: 0, unsupportedCount: 0, unknownCount: 0 },
    };
    const fetchImpl = vi.fn<typeof fetch>(async () => new Response(JSON.stringify(body), { status: 200 }));

    await expect(fetchContentStudioSchema(config(), undefined, fetchImpl)).resolves.toEqual(body);
  });

  it("GETs inventory with query string", async () => {
    const body = { items: [], total: 0, skip: 0, take: 25, truncated: false, scanned: 0 };
    const fetchImpl = vi.fn<typeof fetch>(async () => new Response(JSON.stringify(body), { status: 200 }));

    await fetchContentStudioInventory(
      config(),
      { skip: 25, take: 25, search: "home", publicationStatus: "published" },
      undefined,
      fetchImpl,
    );

    const url = String(fetchImpl.mock.calls[0][0]);
    expect(url).toContain("/umbraco/management/api/v1/umbfy/content-studio/inventory?");
    expect(url).toContain("skip=25");
    expect(url).toContain("search=home");
    expect(url).toContain("publicationStatus=published");
  });
});
