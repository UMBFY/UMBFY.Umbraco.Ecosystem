import { describe, expect, it, vi } from "vitest";
import { fetchDependencyImpact } from "../api/impact.api.js";

describe("Impact filter query mapping", () => {
  it("maps direction depth health culture filters to API query", async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      json: async () => ({
        status: "success",
        indexStatus: "healthy",
        risk: "high",
        riskReason: "highReferencedByPublishedContent",
        rootName: "About",
        summary: {
          directInboundCount: 1,
          directOutboundCount: 0,
          unhealthyRelationshipCount: 0,
          contentRelationshipCount: 1,
          mediaRelationshipCount: 0,
          culturesAffected: ["en-US"],
          highestVisibleRisk: "high",
          riskReason: "highReferencedByPublishedContent",
          hasRestrictedImpact: false,
          isTruncated: false,
        },
        items: [],
        visibleTotal: 0,
        skip: 0,
        take: 25,
        requestedDepth: 1,
        isTruncated: false,
      }),
    });
    vi.stubGlobal("fetch", fetchMock);

    await fetchDependencyImpact(
      async () => ({
        base: "https://example.test",
        credentials: "include",
        token: async () => "token",
      }),
      {
        rootKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
        rootKind: "content",
        direction: "inbound",
        depth: 2,
        health: "Healthy",
        culture: "en-US",
      },
    );

    const [url] = fetchMock.mock.calls[0] as [string];
    expect(url).toContain("direction=inbound");
    expect(url).toContain("depth=2");
    expect(url).toContain("health=Healthy");
    expect(url).toContain("culture=en-US");
  });
});
