import { describe, expect, it } from "vitest";
import {
  formatRelativeTime,
  humanizeActivityKind,
  humanizeClusterReadiness,
  humanizeConnectionStatus,
} from "./status-copy.js";

describe("status-copy", () => {
  it("humanizes connection and cluster readiness", () => {
    expect(humanizeConnectionStatus("Unauthorized")).toBe("Unauthorized");
    expect(humanizeConnectionStatus("Unknown")).toBe("Status unknown");
    expect(humanizeClusterReadiness("BlockedUnhealthyNodes")).toBe("Blocked — unhealthy nodes");
  });

  it("maps activity kinds and relative time", () => {
    expect(humanizeActivityKind("Deployment")).toBe("Promotion");
    expect(formatRelativeTime(new Date(Date.now() - 120_000).toISOString())).toBe("2m ago");
  });
});
