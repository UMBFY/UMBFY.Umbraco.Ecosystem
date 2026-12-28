import { describe, expect, it, vi } from "vitest";
import {
  cancelGenerationJob,
  createJobIdempotencyKey,
  estimateGenerationJob,
  fetchGenerationJob,
  fetchGenerationJobs,
  isCancellableJobState,
  isTerminalJobState,
  submitGenerationJob,
} from "./content-studio-jobs.api.js";

const job = {
  id: "11111111-1111-1111-1111-111111111111",
  state: "Queued",
  revision: 1,
  siteRootKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001",
  contentKey: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0001",
  culture: "en",
  scopeKind: "Improve",
  jobType: "generate-fields",
  requestedRoles: ["pageHeading"],
  requestedByPrincipalKey: "cccccccc-cccc-cccc-cccc-cccccccc0001",
  providerConnectionId: "dddddddd-dddd-dddd-dddd-dddddddd0001",
  providerId: "fake",
  modelId: "demo",
  idempotencyKey: "abc",
  attemptCount: 0,
  maxAttempts: 3,
  cancelRequested: false,
  estimatedUsage: 140,
  actualUsage: 0,
  usageEstimated: true,
  correlationId: "eeeeeeee-eeee-eeee-eeee-eeeeeeee0001",
  proposalId: "00000000-0000-0000-0000-000000000000",
  createdUtc: "2026-12-04T00:00:00Z",
  expiresUtc: "2026-12-34T00:00:00Z",
};

describe("content-studio-jobs.api", () => {
  it("lists and gets jobs", async () => {
    const fetchImpl = vi.fn(async (url: string) => {
      if (String(url).includes(job.id)) {
        return new Response(JSON.stringify(job), { status: 200 });
      }
      return new Response(JSON.stringify({ items: [job], total: 1, skip: 0, take: 20 }), { status: 200 });
    });
    const list = await fetchGenerationJobs(
      async () => ({ token: async () => "t" }),
      { state: "Queued" },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(list.items).toHaveLength(1);
    const one = await fetchGenerationJob(
      async () => ({ token: async () => "t" }),
      job.id,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(one.state).toBe("Queued");
    expect(JSON.stringify(one)).not.toMatch(/sk-|prompt|credential/i);
  });

  it("sends cultureScoped for invariant culture filter without dropping scope", async () => {
    const fetchImpl = vi.fn(async (url: string) => {
      expect(String(url)).toContain("cultureScoped=true");
      expect(String(url)).not.toContain("culture=");
      return new Response(JSON.stringify({ items: [], total: 0, skip: 0, take: 20 }), { status: 200 });
    });
    await fetchGenerationJobs(
      async () => ({ token: async () => "t" }),
      { siteRootKey: job.siteRootKey, culture: "", cultureScoped: true },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
  });

  it("sends culture and cultureScoped together for a selected culture", async () => {
    const fetchImpl = vi.fn(async (url: string) => {
      expect(String(url)).toContain("culture=en-US");
      expect(String(url)).toContain("cultureScoped=true");
      return new Response(JSON.stringify({ items: [], total: 0, skip: 0, take: 20 }), { status: 200 });
    });
    await fetchGenerationJobs(
      async () => ({ token: async () => "t" }),
      { culture: "en-US", cultureScoped: true },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
  });

  it("estimates, submits and cancels with POST", async () => {
    const fetchImpl = vi.fn(async (_url: string, init?: RequestInit) => {
      expect(init?.method).toBe("POST");
      if (String(_url).endsWith("/estimate")) {
        return new Response(
          JSON.stringify({
            estimatedUsage: 140,
            requiresConfirmation: false,
            confirmationBound: "bound",
            expiresUtc: "2026-12-04T01:00:00Z",
          }),
          { status: 200 },
        );
      }
      if (String(_url).endsWith("/cancel")) {
        return new Response(JSON.stringify({ ...job, state: "Cancelled", cancelRequested: true }), { status: 200 });
      }
      return new Response(JSON.stringify(job), { status: 201 });
    });
    const estimate = await estimateGenerationJob(
      async () => ({ token: async () => "t" }),
      {
        siteRootKey: job.siteRootKey,
        contentKey: job.contentKey,
        providerConnectionId: job.providerConnectionId,
      },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(estimate.estimatedUsage).toBe(140);
    const submitted = await submitGenerationJob(
      async () => ({ token: async () => "t" }),
      {
        siteRootKey: job.siteRootKey,
        contentKey: job.contentKey,
        providerConnectionId: job.providerConnectionId,
        idempotencyKey: createJobIdempotencyKey(),
      },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(submitted.id).toBe(job.id);
    const cancelled = await cancelGenerationJob(
      async () => ({ token: async () => "t" }),
      job.id,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(cancelled.state).toBe("Cancelled");
  });

  it("classifies terminal and cancellable states", () => {
    expect(isTerminalJobState("Completed")).toBe(true);
    expect(isTerminalJobState("Queued")).toBe(false);
    expect(isCancellableJobState("Running", false)).toBe(true);
    expect(isCancellableJobState("Running", true)).toBe(false);
  });

  it("submits business-aware payload with exclusions and objective", async () => {
    const excluded = "ffffffff-ffff-ffff-ffff-ffffffff0001";
    const fetchImpl = vi.fn(async (_url: string, init?: RequestInit) => {
      const request = JSON.parse(String(init?.body));
      expect(request.includeBusinessContext).toBe(true);
      expect(request.generationObjective).toBe("improve-headings");
      expect(request.excludedKnowledgeSourceIds).toEqual([excluded]);
      return new Response(JSON.stringify(job), { status: 201 });
    });
    await submitGenerationJob(
      async () => ({ token: async () => "t" }),
      {
        siteRootKey: job.siteRootKey,
        contentKey: job.contentKey,
        providerConnectionId: job.providerConnectionId,
        includeBusinessContext: true,
        generationObjective: "improve-headings",
        excludedKnowledgeSourceIds: [excluded],
      },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
  });
});
