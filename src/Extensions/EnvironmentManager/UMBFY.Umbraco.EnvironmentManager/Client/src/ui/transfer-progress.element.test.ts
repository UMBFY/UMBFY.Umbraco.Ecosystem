import { describe, expect, it } from "vitest";
import type { DeploymentDto } from "../api/deployments.api.js";
import "./transfer-progress.element.js";

function sampleDeployment(overrides: Partial<DeploymentDto> = {}): DeploymentDto {
  return {
    id: "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
    planId: "plan-1",
    planFingerprint: "fp",
    sourceEnvironmentId: "src",
    targetEnvironmentId: "tgt",
    status: "Running",
    startedBy: "tester",
    startedUtc: "2026-10-08T00:00:00Z",
    schemaVersion: "1",
    policyVersion: "1",
    deploymentFingerprint: "dfp",
    succeededSteps: 2,
    failedSteps: 0,
    totalSteps: 4,
    cancellationRequested: false,
    steps: [
      {
        id: "s1",
        sequence: 1,
        operation: "Create",
        kind: "DocumentType",
        identity: "a",
        displayName: "Article",
        status: "Succeeded",
        planStepFingerprint: "p1",
      },
      {
        id: "s2",
        sequence: 2,
        operation: "Update",
        kind: "DocumentType",
        identity: "b",
        displayName: "Product",
        status: "Running",
        planStepFingerprint: "p2",
      },
    ],
    ...overrides,
  };
}

describe("umbfy-em-transfer-progress", () => {
  it("renders durable progress percentage from deployment steps", async () => {
    const el = document.createElement("umbfy-em-transfer-progress") as HTMLElement & {
      deployment?: DeploymentDto;
      sourceName: string;
      targetName: string;
      updateComplete: Promise<unknown>;
    };
    el.deployment = sampleDeployment();
    el.sourceName = "DEV";
    el.targetName = "STAGING";
    document.body.appendChild(el);
    await el.updateComplete;
    const text = el.shadowRoot?.textContent ?? "";
    expect(text).toContain("DEV → STAGING");
    expect(text).toContain("50%");
    expect(text).toContain("2 / 4");
    expect(text).toContain("Current:");
    expect(text).toContain("Product");
    el.remove();
  });

  it("uses indeterminate indicator when total steps unknown", async () => {
    const el = document.createElement("umbfy-em-transfer-progress") as HTMLElement & {
      deployment?: DeploymentDto;
      updateComplete: Promise<unknown>;
    };
    el.deployment = sampleDeployment({ totalSteps: 0, succeededSteps: 0 });
    document.body.appendChild(el);
    await el.updateComplete;
    expect(el.shadowRoot?.querySelector(".indet")).toBeTruthy();
    el.remove();
  });
});
