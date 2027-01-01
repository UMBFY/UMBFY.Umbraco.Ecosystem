import { describe, expect, it, vi } from "vitest";
import { InqivoAnalyticsApi, analyticsRange, shiftUtcDate } from "./inqivo-analytics.js";

describe("Analytics client", () => {
  it("uses bounded inclusive UTC date selections and exclusive API end dates", () => {
    expect(analyticsRange("2026-12-30", "2027-01-01", "2027-01-01")).toEqual({ from: "2026-12-30", before: "2027-01-02" });
    expect(analyticsRange("2026-10-01", "2027-01-01", "2027-01-01")).toBeNull();
    expect(analyticsRange("2027-01-02", "2027-01-02", "2027-01-01")).toBeNull();
    expect(analyticsRange("2026-02-30", "2026-03-01", "2027-01-01")).toBeNull();
    expect(shiftUtcDate("2026-12-31", 1)).toBe("2027-01-01");
  });

  it("reads an authorized panel with other panels absent and no cache", async () => {
    const fetcher = vi.fn<typeof fetch>().mockResolvedValue(new Response(JSON.stringify({
      from: "2027-01-01", before: "2027-01-02", asOf: "2027-01-01", submissions: { total: 2, days: [{ date: "2027-01-01", count: 2 }] },
      leads: null, workflows: null,
    })));
    const api = new InqivoAnalyticsApi({ token: async () => "test-token" }, fetcher);
    const signal = new AbortController().signal;
    const result = await api.read("test-root", "2027-01-01", "2027-01-02", signal);
    expect(result.submissions?.total).toBe(2);
    expect(result.leads).toBeNull();
    expect(result.workflows).toBeNull();
    expect(fetcher).toHaveBeenCalledWith("/umbraco/management/api/v1/umbfy/inqivo/analytics/test-root?from=2027-01-01&before=2027-01-02",
      expect.objectContaining({ cache: "no-store", signal, headers: { Accept: "application/json", Authorization: "Bearer test-token" } }));
  });

  it("rejects mismatched buckets and forbidden requests without reading raw errors", async () => {
    const fetcher = vi.fn<typeof fetch>()
      .mockResolvedValueOnce(new Response(JSON.stringify({
        from: "2027-01-01", before: "2027-01-02", asOf: "2027-01-01",
        submissions: { total: 5, days: [{ date: "2027-01-01", count: 1 }] },
      })))
      .mockResolvedValueOnce(new Response("private diagnostic", { status: 403 }));
    const api = new InqivoAnalyticsApi({ token: async () => "test-token" }, fetcher);
    const signal = new AbortController().signal;
    await expect(api.read("test-root", "2027-01-01", "2027-01-02", signal)).rejects.toMatchObject({ kind: "failed" });
    await expect(api.read("test-root", "2027-01-01", "2027-01-02", signal)).rejects.toMatchObject({ kind: "forbidden" });
  });
});
