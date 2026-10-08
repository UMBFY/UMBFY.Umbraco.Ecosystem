import { describe, expect, it, vi } from "vitest";
import { fetchDashboard, sortTopology, topologyOrder } from "./dashboard.api.js";

describe("dashboard.api", () => {
  it("fetches dashboard summary", async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => ({
        environments: { total: 0, connected: 0, healthy: 0, items: [] },
        deployments: {
          active: 0,
          succeeded: 0,
          failed: 0,
          partiallyApplied: 0,
          recoveryRequired: 0,
          verificationMismatch: 0,
          recent: [],
        },
        approvals: { pending: 0, highRisk: 0, stale: 0 },
        drift: { environmentsWithActiveFindings: 0 },
        recentActivity: [],
        setupIncomplete: true,
      }),
    });
    vi.stubGlobal("fetch", fetchMock);

    const result = await fetchDashboard(async () => ({
      base: "https://host",
      token: async () => "tok",
    }));

    expect(result.setupIncomplete).toBe(true);
    expect(fetchMock).toHaveBeenCalledWith(
      "https://host/umbraco/management/api/v1.0/umbfy/environment-manager/dashboard",
      expect.objectContaining({ headers: expect.anything() }),
    );
    vi.unstubAllGlobals();
  });

  it("orders topology Local → Dev → Staging → Prod", () => {
    expect(topologyOrder("Local")).toBeLessThan(topologyOrder("Development"));
    expect(topologyOrder("Development")).toBeLessThan(topologyOrder("Staging"));
    expect(topologyOrder("Staging")).toBeLessThan(topologyOrder("Production"));
    const sorted = sortTopology([
      {
        id: "1",
        name: "Prod",
        environmentType: "Production",
        connectionStatus: "Healthy",
      },
      {
        id: "2",
        name: "Local",
        environmentType: "Local",
        connectionStatus: "Healthy",
      },
    ]);
    expect(sorted[0].name).toBe("Local");
    expect(sorted[1].name).toBe("Prod");
  });
});
