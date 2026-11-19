import { describe, expect, it, vi } from "vitest";
import {
  byActionPriority,
  fetchReadiness,
  groupByCategory,
  type ReadinessCheckDto,
  type ReadinessReportDto,
} from "./readiness.api.js";

function check(partial: Partial<ReadinessCheckDto>): ReadinessCheckDto {
  return {
    id: "x",
    category: "Identity",
    title: "Check",
    status: "Pass",
    detail: "",
    isBlocking: false,
    ...partial,
  };
}

const report: ReadinessReportDto = {
  isReady: false,
  headline: "1 issue to fix before promoting schema.",
  worstStatus: "Fail",
  passCount: 1,
  warnCount: 1,
  failCount: 1,
  generatedUtc: new Date().toISOString(),
  checks: [
    check({ id: "a", status: "Pass" }),
    check({ id: "b", category: "Security", status: "Warn" }),
    check({ id: "c", category: "Security", status: "Fail", isBlocking: true }),
  ],
};

describe("readiness.api", () => {
  it("loads the readiness report", async () => {
    const fetchMock = vi.fn().mockResolvedValue({ ok: true, status: 200, json: async () => report });
    vi.stubGlobal("fetch", fetchMock);

    const loaded = await fetchReadiness(async () => ({ token: async () => "tok" }));

    expect(loaded.failCount).toBe(1);
    expect(fetchMock.mock.calls[0][0]).toContain("/setup/readiness");
    vi.unstubAllGlobals();
  });

  it("groups checks by category keeping server order", () => {
    const groups = groupByCategory(report);

    expect(groups.map((g) => g.category)).toEqual(["Identity", "Security"]);
    expect(groups[1].checks.map((c) => c.id)).toEqual(["b", "c"]);
  });

  it("sorts blocking failures first, then failures, warnings, passes", () => {
    const sorted = [
      check({ id: "pass", status: "Pass" }),
      check({ id: "warn", status: "Warn" }),
      check({ id: "fail", status: "Fail" }),
      check({ id: "blocking", status: "Fail", isBlocking: true }),
      check({ id: "skipped", status: "Skipped" }),
    ].sort(byActionPriority);

    expect(sorted.map((c) => c.id)).toEqual(["blocking", "fail", "warn", "pass", "skipped"]);
  });

  it("tolerates a missing report", () => {
    expect(groupByCategory(undefined)).toEqual([]);
  });
});
