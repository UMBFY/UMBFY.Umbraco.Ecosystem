import { describe, expect, it } from "vitest";
import { FormsError } from "../api/inqivo-forms.js";
import { diagnosticsError, executionDate, executionFailureLabel, executionStateLabel, validExecutionFilters } from "./workflow-diagnostics.model.js";

describe("workflow diagnostics presentation", () => {
  it("uses fixed, non-sensitive labels and bounded ID/date filters", () => {
    expect(executionStateLabel("deadLettered")).toBe("Dead-lettered");
    expect(executionFailureLabel("invalidStoredDefinition")).toBe("Stored configuration unavailable");
    expect(executionFailureLabel("emailDispatchStarted")).toBe("Email dispatch started");
    expect(executionFailureLabel("emailOutcomeUnknown")).toBe("Email outcome unknown — not retried");
    expect(executionFailureLabel("webhookDispatchStarted")).toBe("Webhook dispatch started");
    expect(executionFailureLabel("webhookOutcomeUnknown")).toBe("Webhook outcome unknown — not retried");
    expect(executionFailureLabel(null)).toBe("—");
    expect(executionDate("not a date")).toBe("Unavailable");
    expect(validExecutionFilters({ executionId: "not a guid" })).toBe(false);
    expect(validExecutionFilters({ executionId: "00000000-0000-0000-0000-000000000000" })).toBe(false);
    expect(validExecutionFilters({ executionId: "f1234567-1234-1234-1234-123456789012", from: "2026-01-01", before: "2026-02-01" })).toBe(true);
    expect(validExecutionFilters({ from: "2026-02-01", before: "2026-02-01" })).toBe(false);
    expect(diagnosticsError(new FormsError("forbidden"))).toContain("permission");
  });
});
