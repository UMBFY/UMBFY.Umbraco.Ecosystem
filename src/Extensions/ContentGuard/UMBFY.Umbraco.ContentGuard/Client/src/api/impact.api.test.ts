import { describe, expect, it, vi } from "vitest";
import { fetchDependencyImpact } from "./impact.api.js";

describe("fetchDependencyImpact", () => {
  it("calls the management API with query parameters", async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      json: async () => ({
        status: "success",
        indexStatus: "healthy",
        risk: "low",
        rootKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
        rootKind: "content",
        summary: {
          directInboundCount: 0,
          directOutboundCount: 0,
          unhealthyRelationshipCount: 0,
          contentRelationshipCount: 0,
          mediaRelationshipCount: 0,
          culturesAffected: [],
          highestVisibleRisk: "low",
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

    const result = await fetchDependencyImpact(
      async () => ({
        base: "https://example.test",
        credentials: "include",
        token: async () => "token",
      }),
      {
        rootKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
        rootKind: "content",
        direction: "both",
        depth: 1,
        skip: 0,
        take: 25,
        culture: "en-US",
      },
    );

    expect(result.risk).toBe("low");
    expect(fetchMock).toHaveBeenCalledOnce();
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(url).toContain("/umbraco/management/api/v1/umbfy/content-guard/impact?");
    expect(url).toContain("rootKind=content");
    expect(url).toContain("direction=both");
    expect(url).toContain("depth=1");
    expect(url).toContain("culture=en-US");
    expect(init.headers).toMatchObject({ Authorization: "Bearer token" });
  });

  it("surfaces HTTP errors without leaking response bodies", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: false,
        status: 404,
      }),
    );

    await expect(
      fetchDependencyImpact(
        async () => ({
          base: "https://example.test",
          credentials: "include",
          token: async () => "token",
        }),
        {
          rootKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
          rootKind: "media",
        },
      ),
    ).rejects.toMatchObject({ status: 404 });
  });
});
