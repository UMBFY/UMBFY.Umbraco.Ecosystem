import { describe, expect, it, vi } from "vitest";
import { fetchWhereUsed } from "./where-used.api.js";

describe("fetchWhereUsed", () => {
  it("calls the management API with query parameters", async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      json: async () => ({
        targetKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
        targetKind: "content",
        items: [],
        total: 0,
        skip: 0,
        take: 25,
        indexHealthy: true,
        indexMayBeStale: false,
      }),
    });
    vi.stubGlobal("fetch", fetchMock);

    const result = await fetchWhereUsed(
      async () => ({
        base: "https://example.test",
        credentials: "include",
        token: async () => "token",
      }),
      {
        targetKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
        targetKind: "content",
        skip: 0,
        take: 25,
      },
    );

    expect(result.total).toBe(0);
    expect(fetchMock).toHaveBeenCalledOnce();
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(url).toContain("/umbraco/management/api/v1/umbfy/content-guard/where-used?");
    expect(url).toContain("targetKind=content");
    expect(init.headers).toMatchObject({ Authorization: "Bearer token" });
  });

  it("surfaces HTTP errors without leaking response bodies", async () => {
    vi.stubGlobal(
      "fetch",
      vi.fn().mockResolvedValue({
        ok: false,
        status: 403,
      }),
    );

    await expect(
      fetchWhereUsed(
        async () => ({
          base: "https://example.test",
          credentials: "include",
          token: async () => "token",
        }),
        {
          targetKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
          targetKind: "media",
        },
      ),
    ).rejects.toMatchObject({ status: 403 });
  });
});
