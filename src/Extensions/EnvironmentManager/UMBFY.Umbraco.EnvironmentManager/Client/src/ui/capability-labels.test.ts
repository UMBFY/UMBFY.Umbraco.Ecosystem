import { describe, expect, it } from "vitest";
import { humanizeCapabilities, humanizeCapability } from "./capability-labels.js";

describe("capability-labels", () => {
  it("maps known capability identifiers to friendly labels", () => {
    expect(humanizeCapability("SchemaComparison")).toBe("Schema comparison");
    expect(humanizeCapability("EnvironmentBootstrap")).toBe("Environment bootstrap");
    expect(humanizeCapability("AdvancedApprovals")).toBe("Advanced approvals");
  });

  it("falls back to spaced PascalCase for unknown ids", () => {
    expect(humanizeCapability("CustomThingCapability")).toBe("Custom Thing Capability");
  });

  it("maps arrays", () => {
    expect(humanizeCapabilities(["Verification", "Recovery"])).toEqual(["Verification", "Recovery"]);
  });
});
