import { describe, expect, it } from "vitest";
import type { WorkflowAction, WorkflowField, WorkflowProvider } from "../api/inqivo-workflows.js";
import { eligibleFields, shiftWorkflowAction, validWorkflow, workflowDirty } from "./workflow-builder.model.js";

describe("workflow designer model", () => {
  const fields: WorkflowField[] = [{ id: "email", label: "Email", kind: "email" }, { id: "name", label: "Name", kind: "shortText" }];
  const providers: WorkflowProvider[] = [{ alias: "confirmation-email", inputs: [{ name: "recipient", required: true, allowedKinds: ["email"] }] }];
  const action: WorkflowAction = { id: "one", providerAlias: "confirmation-email", bindings: [{ name: "recipient", fieldId: "email" }] };

  it("allows only matching published field kinds and required mappings", () => {
    expect(eligibleFields(providers[0].inputs[0], fields)).toEqual([fields[0]]);
    expect(validWorkflow([action], providers, fields)).toBe(true);
    expect(validWorkflow([{ ...action, bindings: [] }], providers, fields)).toBe(false);
    expect(validWorkflow([{ ...action, bindings: [{ name: "recipient", fieldId: "name" }] }], providers, fields)).toBe(false);
    expect(validWorkflow([action, action], providers, fields)).toBe(false);
    expect(validWorkflow([{ ...action, providerAlias: "unknown" }], providers, fields)).toBe(false);
    expect(validWorkflow([], providers, fields)).toBe(true);
  });

  it("reorders without mutating the saved snapshot and detects changes", () => {
    const second = { ...action, id: "two" };
    const original = [action, second];
    const reordered = shiftWorkflowAction(original, second.id, -1);
    expect(reordered).toEqual([second, action]);
    expect(original).toEqual([action, second]);
    expect(workflowDirty(reordered, original)).toBe(true);
    expect(shiftWorkflowAction(original, action.id, -1)).toBe(original);
  });
});
