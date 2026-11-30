import { describe, expect, it } from "vitest";
import { humanizeCapabilities, humanizeCapability } from "./capability-labels.js";

/**
 * Every identifier in EnvironmentManagerCapabilities, copied verbatim.
 *
 * The previous tests asserted names the product never emits ("SchemaComparison",
 * "EnvironmentBootstrap", "AdvancedApprovals"), so they stayed green while every real capability
 * rendered as a bare leaf: four rows reading "Execute", two reading "Advanced", and "Basic" and
 * "Create" for drift detection and promotion planning.
 */
const CAPABILITY_IDS = [
  "EnvironmentManager.Dashboard",
  "EnvironmentManager.ConnectionDiagnostics",
  "EnvironmentManager.Snapshots",
  "EnvironmentManager.Compare",
  "EnvironmentManager.Drift.Basic",
  "Promotion.Plan.Create",
  "Promotion.Execute",
  "Bootstrap.Execute",
  "Verification.Execute",
  "Recovery.Execute",
  "EnvironmentManager.MultiEnvironment",
  "Approval.Advanced",
  "Cluster.Advanced",
  "Governance.Advanced",
  "Enterprise.IntegrationHooks",
];

describe("capability-labels", () => {
  it("gives every real capability a distinct label", () => {
    const labels = humanizeCapabilities(CAPABILITY_IDS);

    // This is the assertion that matters. The panel lists capabilities one per line, so two sharing a
    // label is indistinguishable from a duplicate row to the person reading it.
    expect(new Set(labels).size).toBe(CAPABILITY_IDS.length);
  });

  it("never renders a bare leaf segment", () => {
    for (const id of CAPABILITY_IDS) {
      const label = humanizeCapability(id);
      expect(label).not.toBe("Execute");
      expect(label).not.toBe("Advanced");
      expect(label).not.toBe("Basic");
      expect(label).not.toBe("Create");
    }
  });

  it("maps the identifiers the panel actually receives", () => {
    expect(humanizeCapability("Promotion.Execute")).toBe("Promotion execution");
    expect(humanizeCapability("Bootstrap.Execute")).toBe("Environment bootstrap");
    expect(humanizeCapability("Approval.Advanced")).toBe("Advanced approvals");
    expect(humanizeCapability("EnvironmentManager.Drift.Basic")).toBe("Drift detection");
  });

  it("keeps an unmapped id readable and whole", () => {
    // A capability added to the package before this map should look unpolished, not like a duplicate
    // of a row that is already there.
    expect(humanizeCapability("Future.Thing.Execute")).toBe("Future Thing Execute");
  });

  it("maps arrays and tolerates nothing", () => {
    expect(humanizeCapabilities(["Recovery.Execute"])).toEqual(["Recovery"]);
    expect(humanizeCapabilities(undefined)).toEqual([]);
    expect(humanizeCapabilities(null)).toEqual([]);
  });
});
