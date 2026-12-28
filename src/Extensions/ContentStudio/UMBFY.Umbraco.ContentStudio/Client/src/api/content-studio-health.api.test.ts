import { describe, expect, it, vi } from "vitest";
import {
  failedFindings,
  fetchContentHealthItem,
  fetchContentHealthPage,
  fetchContentHealthSummary,
  formatCoverage,
  formatScore,
  type ContentHealthFinding,
} from "./content-studio-health.api.js";
import { ContentStudioRequestError, type ContentStudioAuthConfig } from "./content-studio-http.js";

function config(): () => Promise<ContentStudioAuthConfig> {
  return async () => ({ base: "https://site.test", token: async () => "tok", credentials: "same-origin" });
}

function finding(overrides: Partial<ContentHealthFinding>): ContentHealthFinding {
  return {
    ruleId: "r",
    ruleVersion: "1",
    category: "seoReadiness",
    severity: "warning",
    status: "fail",
    title: "t",
    explanation: "e",
    remediation: "fix",
    ...overrides,
  };
}

describe("content studio health API clients", () => {
  it("GETs the summary with scope and filters", async () => {
    const body = { scoringPolicyVersion: "content-health-v1-provisional", assessedCount: 0 };
    const fetchImpl = vi.fn<typeof fetch>(async () => new Response(JSON.stringify(body), { status: 200 }));

    await expect(
      fetchContentHealthSummary(config(), { assessmentScope: "published", documentTypeAlias: "page" }, undefined, fetchImpl),
    ).resolves.toEqual(body);

    const url = String(fetchImpl.mock.calls[0][0]);
    expect(url).toContain("https://site.test/umbraco/management/api/v1/umbfy/content-studio/health/summary?");
    expect(url).toContain("assessmentScope=published");
    expect(url).toContain("documentTypeAlias=page");
    expect(fetchImpl.mock.calls[0][1]).toMatchObject({ method: "GET" });
  });

  it("GETs the summary without a query string when none is given", async () => {
    const fetchImpl = vi.fn<typeof fetch>(async () => new Response("{}", { status: 200 }));
    await fetchContentHealthSummary(config(), {}, undefined, fetchImpl);
    expect(fetchImpl.mock.calls[0][0]).toBe(
      "https://site.test/umbraco/management/api/v1/umbfy/content-studio/health/summary",
    );
  });

  it("GETs the paged list with query string and skips empty values", async () => {
    const body = {
      items: [],
      total: 0,
      skip: 25,
      take: 25,
      truncated: false,
      scanned: 0,
      scoringPolicyVersion: "content-health-v1-provisional",
      assessmentScope: "draft",
    };
    const fetchImpl = vi.fn<typeof fetch>(async () => new Response(JSON.stringify(body), { status: 200 }));

    await fetchContentHealthPage(
      config(),
      { skip: 25, take: 25, assessmentScope: "draft", category: "seoReadiness", severity: "critical", search: "" },
      undefined,
      fetchImpl,
    );

    const url = String(fetchImpl.mock.calls[0][0]);
    expect(url).toContain("/umbraco/management/api/v1/umbfy/content-studio/health?");
    expect(url).toContain("skip=25");
    expect(url).toContain("category=seoReadiness");
    expect(url).toContain("severity=critical");
    expect(url).not.toContain("search=");
  });

  it("GETs one assessment by key", async () => {
    const key = "11111111-1111-1111-1111-111111111111";
    const fetchImpl = vi.fn<typeof fetch>(async () => new Response("{}", { status: 200 }));

    await fetchContentHealthItem(config(), key, { assessmentScope: "published", culture: "en-US" }, undefined, fetchImpl);

    const url = String(fetchImpl.mock.calls[0][0]);
    expect(url).toContain(`/umbraco/management/api/v1/umbfy/content-studio/health/${key}?`);
    expect(url).toContain("assessmentScope=published");
    expect(url).toContain("culture=en-US");
  });

  it("sends the bearer token", async () => {
    const fetchImpl = vi.fn<typeof fetch>(async () => new Response("{}", { status: 200 }));
    await fetchContentHealthSummary(config(), {}, undefined, fetchImpl);
    expect(fetchImpl.mock.calls[0][1]?.headers).toMatchObject({ Authorization: "Bearer tok" });
  });

  it("surfaces access refusals as request errors", async () => {
    const fetchImpl = vi.fn<typeof fetch>(async () => new Response("", { status: 403 }));
    await expect(fetchContentHealthSummary(config(), {}, undefined, fetchImpl)).rejects.toMatchObject({
      status: 403,
    });
    await expect(fetchContentHealthSummary(config(), {}, undefined, fetchImpl)).rejects.toBeInstanceOf(
      ContentStudioRequestError,
    );
  });

  it("surfaces not-found for a missing item", async () => {
    const fetchImpl = vi.fn<typeof fetch>(async () => new Response("", { status: 404 }));
    await expect(
      fetchContentHealthItem(config(), "11111111-1111-1111-1111-111111111111", {}, undefined, fetchImpl),
    ).rejects.toMatchObject({ status: 404 });
  });
});

describe("content health helpers", () => {
  it("keeps only failed findings, most severe first", () => {
    const result = failedFindings([
      finding({ ruleId: "a", severity: "advisory" }),
      finding({ ruleId: "b", severity: "critical" }),
      finding({ ruleId: "c", status: "pass" }),
      finding({ ruleId: "d", status: "unknown", severity: "critical" }),
      finding({ ruleId: "e", severity: "warning" }),
    ]);
    expect(result.map((f) => f.ruleId)).toEqual(["b", "e", "a"]);
  });

  it("never turns insufficient evidence into a score", () => {
    expect(formatScore(null)).toBeUndefined();
    expect(formatScore(undefined)).toBeUndefined();
    expect(formatScore(0)).toBe("0");
    expect(formatScore(82.46)).toBe("82");
  });

  it("formats coverage as a percentage", () => {
    expect(formatCoverage(0.5)).toBe("50%");
    expect(formatCoverage(0.347)).toBe("35%");
  });
});
