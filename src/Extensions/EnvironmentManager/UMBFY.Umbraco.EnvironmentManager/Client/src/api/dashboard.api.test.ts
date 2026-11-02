import { describe, expect, it } from "vitest";
import {
  buildDefaultTopologySlots,
  computeSystemReadiness,
  sortTopology,
  topologyOrder,
  type DashboardSummaryDto,
} from "./dashboard.api.js";

describe("dashboard.api topology helpers", () => {
  it("orders environment types Local → … → Production", () => {
    expect(topologyOrder("Local")).toBeLessThan(topologyOrder("Staging"));
    expect(topologyOrder("Staging")).toBeLessThan(topologyOrder("Production"));
    const sorted = sortTopology([
      { id: "p", name: "Prod", environmentType: "Production", connectionStatus: "Healthy" },
      { id: "l", name: "Local", environmentType: "Local", connectionStatus: "Healthy" },
      { id: "s", name: "Staging", environmentType: "Staging", connectionStatus: "Healthy" },
    ]);
    expect(sorted.map((x) => x.environmentType)).toEqual(["Local", "Staging", "Production"]);
  });

  it("fills Staging/Production templates without inventing healthy remotes", () => {
    const slots = buildDefaultTopologySlots([
      {
        id: "l",
        name: "Local",
        environmentType: "Local",
        connectionStatus: "Healthy",
        isLocalInstance: true,
      },
    ]);
    expect(slots).toHaveLength(3);
    expect(slots[0].kind).toBe("configured");
    expect(slots[1]).toMatchObject({ kind: "template", template: "Staging" });
    expect(slots[2]).toMatchObject({ kind: "template", template: "Production" });
  });

  it("does not report System healthy when environments are unhealthy", () => {
    const data = {
      environments: { total: 2, connected: 1, healthy: 1, items: [] },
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
      setupIncomplete: false,
    } satisfies DashboardSummaryDto;
    expect(computeSystemReadiness(data).label).toBe("Degraded");
  });

  it("does not report System healthy for unauthorized remotes or incomplete setup", () => {
    const base = {
      environments: {
        total: 1,
        connected: 0,
        healthy: 0,
        items: [
          {
            id: "r",
            name: "Staging",
            environmentType: "Staging",
            connectionStatus: "Unauthorized",
          },
        ],
      },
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
      setupIncomplete: false,
    } satisfies DashboardSummaryDto;
    expect(computeSystemReadiness(base).label).toBe("Authorization required");
    expect(computeSystemReadiness({ ...base, setupIncomplete: true }).label).toBe("Setup incomplete");
  });

  it("reports System healthy only when all registered environments are healthy", () => {
    const data = {
      environments: {
        total: 1,
        connected: 1,
        healthy: 1,
        items: [
          {
            id: "l",
            name: "Local",
            environmentType: "Local",
            connectionStatus: "Healthy",
            isLocalInstance: true,
          },
        ],
      },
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
      setupIncomplete: false,
    } satisfies DashboardSummaryDto;
    expect(computeSystemReadiness(data).label).toBe("System healthy");
  });
});
