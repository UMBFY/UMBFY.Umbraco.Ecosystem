import { describe, expect, it, vi } from "vitest";
import { listDeployments, listDeploymentsPage } from "./deployments.api.js";

const config = async () => ({ token: async () => "tok" });

function stubJson(payload: unknown) {
  const fetchMock = vi.fn().mockResolvedValue({ ok: true, status: 200, json: async () => payload });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

describe("listDeploymentsPage", () => {
  it("sends the filters and the page window to the server", async () => {
    const fetchMock = stubJson({ items: [], total: 0, skip: 50, take: 25 });

    await listDeploymentsPage(config, { status: "Running", activeOnly: true, skip: 50, take: 25 });

    expect(fetchMock.mock.calls[0][0]).toBe(
      "/umbraco/management/api/v1.0/umbfy/environment-manager/deployments?status=Running&activeOnly=true&skip=50&take=25",
    );
    vi.unstubAllGlobals();
  });

  it("returns the envelope's total so the pager can show every page", async () => {
    stubJson({ items: [{ id: "a" }], total: 312, skip: 25, take: 25 });

    const page = await listDeploymentsPage(config, { skip: 25, take: 25 });

    expect(page).toMatchObject({ total: 312, skip: 25, take: 25 });
    expect(page.items).toHaveLength(1);
    vi.unstubAllGlobals();
  });

  it("tolerates a host still returning a bare array", async () => {
    stubJson([{ id: "a" }, { id: "b" }]);

    const page = await listDeploymentsPage(config, { skip: 10, take: 25 });

    expect(page).toMatchObject({ total: 12, skip: 10, take: 25 });
    expect(page.items).toHaveLength(2);
    vi.unstubAllGlobals();
  });

  it("does not throw on a malformed payload", async () => {
    stubJson({ items: null, total: "lots" });

    const page = await listDeploymentsPage(config, { skip: 0, take: 25 });

    expect(page.items).toEqual([]);
    expect(page.total).toBe(0);
    vi.unstubAllGlobals();
  });

  it("raises the HTTP status when the request fails", async () => {
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue({ ok: false, status: 403 }));

    await expect(listDeploymentsPage(config)).rejects.toThrow(/403/);
    vi.unstubAllGlobals();
  });
});

describe("listDeployments", () => {
  it("unwraps the page for the recent-activity widgets", async () => {
    stubJson({ items: [{ id: "a" }], total: 99, skip: 0, take: 5 });

    await expect(listDeployments(config, { take: 5 })).resolves.toHaveLength(1);
    vi.unstubAllGlobals();
  });
});
