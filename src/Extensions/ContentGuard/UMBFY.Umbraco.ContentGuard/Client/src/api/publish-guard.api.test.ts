import { describe, expect, it } from "vitest";
import { publishGuardNeedsInterruption } from "./publish-guard.api.js";

describe("publish-guard.api helpers", () => {
  it("interrupts for non-safe decisions", () => {
    expect(publishGuardNeedsInterruption("safe")).toBe(false);
    expect(publishGuardNeedsInterruption("warning")).toBe(true);
    expect(publishGuardNeedsInterruption("requiresConfirmation")).toBe(true);
    expect(publishGuardNeedsInterruption("blocked")).toBe(true);
    expect(publishGuardNeedsInterruption("indeterminate")).toBe(true);
    expect(publishGuardNeedsInterruption(undefined)).toBe(false);
  });
});
