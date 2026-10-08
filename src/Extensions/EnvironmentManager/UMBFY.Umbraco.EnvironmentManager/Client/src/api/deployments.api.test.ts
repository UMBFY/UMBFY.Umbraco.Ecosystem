import { describe, expect, it, vi } from "vitest";
import { listDeployments } from "./deployments.api.js";

describe("deployments.api", () => {
  it("lists deployments with optional filters", async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => [],
    });
    vi.stubGlobal("fetch", fetchMock);

    await listDeployments(async () => ({ token: async () => "tok" }), {
      status: "Running",
      take: 10,
    });

    expect(fetchMock).toHaveBeenCalledWith(
      "/umbraco/management/api/v1.0/umbfy/environment-manager/deployments?status=Running&take=10",
      expect.anything(),
    );
    vi.unstubAllGlobals();
  });
});
