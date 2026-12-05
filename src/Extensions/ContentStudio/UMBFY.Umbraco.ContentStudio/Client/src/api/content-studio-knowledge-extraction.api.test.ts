import { describe, expect, it, vi } from "vitest";
import {
  buildKnowledgeInventoryQuery,
  cancelKnowledgeExtractionJob,
  deleteKnowledgeItems,
  discoverKnowledgeSources,
  fetchKnowledgeExtractionJob,
  fetchKnowledgeInventory,
  fetchKnowledgeSourceDetail,
  isActiveKnowledgeJobState,
  isTerminalKnowledgeJobState,
  knowledgeSourceStatusTermKey,
  pollKnowledgeExtractionJobUntilTerminal,
  preflightKnowledgeExtraction,
  reextractKnowledgeSource,
  startKnowledgeExtractionJob,
  summarizeKnowledgeCoverage,
} from "./content-studio-knowledge-extraction.api.js";
import { ContentStudioRequestError } from "./content-studio-http.js";

const auth = async () => ({
  base: "https://host.test",
  token: async () => "tok",
  credentials: "include" as const,
});

const profileId = "11111111-1111-1111-1111-111111111111";
const sourceId = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
const jobId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
const siteRootKey = "cccccccc-cccc-cccc-cccc-cccccccccccc";

function jsonResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

function sampleJob(state = "Queued") {
  return {
    id: jobId,
    profileId,
    state,
    revision: 1,
    siteRootKey,
    culture: "en-US",
    progress: {
      discovered: 1,
      extracted: 0,
      skipped: 0,
      failed: 0,
      truncated: 0,
      sourcesCompleted: 0,
      sourcesFailed: 0,
    },
    attemptCount: 1,
    createdUtc: "2026-01-01T00:00:00Z",
    updatedUtc: "2026-01-01T00:00:00Z",
  };
}

describe("content-studio-knowledge-extraction.api", () => {
  it("posts discover under the profile knowledge-sources route", async () => {
    const fetchImpl = vi.fn(async () =>
      jsonResponse({ candidates: [], truncatedAt: 0, truncated: false }),
    );
    await discoverKnowledgeSources(
      profileId,
      { siteRootKey, culture: "en-US", includeDescendants: true },
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(fetchImpl).toHaveBeenCalledWith(
      `https://host.test/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileId}/knowledge-sources/discover`,
      expect.objectContaining({ method: "POST" }),
    );
    const body = JSON.parse((fetchImpl.mock.calls[0][1] as RequestInit).body as string);
    expect(body.siteRootKey).toBe(siteRootKey);
    expect(body.includeDescendants).toBe(true);
  });

  it("posts preflight and start job under extraction routes", async () => {
    const fetchImpl = vi
      .fn()
      .mockResolvedValueOnce(
        jsonResponse({
          canExtract: true,
          eligibleSources: 2,
          eligibleContentNodes: 2,
          estimatedMaxItems: 40,
          blockingReasons: [],
          warnings: [],
        }),
      )
      .mockResolvedValueOnce(jsonResponse(sampleJob(), 201));

    await preflightKnowledgeExtraction(
      profileId,
      { siteRootKey, culture: "en-US", sourceIds: [sourceId] },
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    await startKnowledgeExtractionJob(
      profileId,
      { siteRootKey, culture: "en-US", sourceIds: [sourceId] },
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );

    expect(fetchImpl.mock.calls[0][0]).toContain(`/knowledge-sources/extraction/preflight`);
    expect(fetchImpl.mock.calls[1][0]).toContain(`/knowledge-sources/extraction/jobs`);
  });

  it("gets and cancels extraction jobs", async () => {
    const fetchImpl = vi
      .fn()
      .mockResolvedValueOnce(jsonResponse(sampleJob("Running")))
      .mockResolvedValueOnce(jsonResponse(sampleJob("Cancelled")));

    await fetchKnowledgeExtractionJob(profileId, jobId, auth, undefined, fetchImpl as unknown as typeof fetch);
    await cancelKnowledgeExtractionJob(profileId, jobId, auth, undefined, fetchImpl as unknown as typeof fetch);

    expect(fetchImpl.mock.calls[0][0]).toContain(`/extraction/jobs/${jobId}`);
    expect(fetchImpl.mock.calls[0][1]).toEqual(expect.objectContaining({ method: "GET" }));
    expect(fetchImpl.mock.calls[1][0]).toContain(`/extraction/jobs/${jobId}/cancel`);
    expect(fetchImpl.mock.calls[1][1]).toEqual(expect.objectContaining({ method: "POST" }));
  });

  it("lists inventory with skip/take/source/status/q query params", async () => {
    const fetchImpl = vi.fn(async () => jsonResponse({ items: [], total: 0, skip: 0, take: 25 }));
    await fetchKnowledgeInventory(
      profileId,
      { skip: 10, take: 25, sourceId, status: "Extracted", q: "welcome" },
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    const url = String(fetchImpl.mock.calls[0][0]);
    expect(url).toContain(`/knowledge-inventory?`);
    expect(url).toContain("skip=10");
    expect(url).toContain("take=25");
    expect(url).toContain(`sourceId=${sourceId}`);
    expect(url).toContain("status=Extracted");
    expect(url).toContain("q=welcome");
  });

  it("loads source detail, reextract and delete items routes", async () => {
    const fetchImpl = vi
      .fn()
      .mockResolvedValueOnce(
        jsonResponse({
          source: { id: sourceId, status: "Stale", itemCount: 3 },
          itemCount: 3,
          sampleItems: [],
          isStale: true,
        }),
      )
      .mockResolvedValueOnce(jsonResponse(sampleJob("Queued"), 201))
      .mockResolvedValueOnce(new Response(null, { status: 204 }));

    await fetchKnowledgeSourceDetail(sourceId, auth, undefined, fetchImpl as unknown as typeof fetch);
    await reextractKnowledgeSource(sourceId, auth, undefined, fetchImpl as unknown as typeof fetch);
    await deleteKnowledgeItems(
      sourceId,
      { expectedSourceRevision: 4, deleteSource: true },
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );

    expect(fetchImpl.mock.calls[0][0]).toContain(`/knowledge-sources/${sourceId}/detail`);
    expect(fetchImpl.mock.calls[1][0]).toContain(`/knowledge-sources/${sourceId}/reextract`);
    expect(String(fetchImpl.mock.calls[2][0])).toContain(`/knowledge-sources/${sourceId}/items?`);
    expect(String(fetchImpl.mock.calls[2][0])).toContain("expectedSourceRevision=4");
    expect(String(fetchImpl.mock.calls[2][0])).toContain("deleteSource=true");
    expect(fetchImpl.mock.calls[2][1]).toEqual(expect.objectContaining({ method: "DELETE" }));
  });

  it("surfaces 403 as ContentStudioRequestError", async () => {
    const forbidden = vi.fn(async () => new Response("", { status: 403 }));
    await expect(
      fetchKnowledgeInventory(profileId, {}, auth, undefined, forbidden as unknown as typeof fetch),
    ).rejects.toMatchObject({ status: 403 } satisfies Partial<ContentStudioRequestError>);
  });

  it("classifies job states and status term keys", () => {
    expect(isActiveKnowledgeJobState("Queued")).toBe(true);
    expect(isActiveKnowledgeJobState("Running")).toBe(true);
    expect(isTerminalKnowledgeJobState("Completed")).toBe(true);
    expect(isTerminalKnowledgeJobState("Failed")).toBe(true);
    expect(isTerminalKnowledgeJobState("Cancelled")).toBe(true);
    expect(isActiveKnowledgeJobState("Completed")).toBe(false);
    expect(knowledgeSourceStatusTermKey("PartiallyExtracted")).toBe("biKnowledgeStatusPartiallyExtracted");
    expect(knowledgeSourceStatusTermKey("Inaccessible")).toBe("biKnowledgeStatusInaccessible");
    expect(knowledgeSourceStatusTermKey("Nope")).toBe("biKnowledgeStatusUnknown");
  });

  it("summarizes extraction coverage without inventing AI readiness", () => {
    const summary = summarizeKnowledgeCoverage([
      { status: "Registered", itemCount: 0 },
      { status: "Extracted", itemCount: 4 },
      { status: "Stale", itemCount: 2 },
      { status: "Inaccessible", itemCount: 0 },
      { status: "Weird", itemCount: 1 },
    ]);
    expect(summary.total).toBe(5);
    expect(summary.registered).toBe(1);
    expect(summary.extracted).toBe(1);
    expect(summary.stale).toBe(1);
    expect(summary.inaccessible).toBe(1);
    expect(summary.other).toBe(1);
    expect(summary.itemCount).toBe(7);
  });

  it("builds inventory query strings consistently", () => {
    expect(buildKnowledgeInventoryQuery({ skip: 0, take: 25 })).toBe("?skip=0&take=25");
    expect(buildKnowledgeInventoryQuery({ q: "hello world" })).toContain("q=hello");
    expect(
      buildKnowledgeInventoryQuery({
        siteRootKey,
        culture: "en-US",
        cultureScoped: true,
        skip: 0,
        take: 50,
      }),
    ).toContain(`siteRootKey=${siteRootKey}`);
    expect(
      buildKnowledgeInventoryQuery({
        siteRootKey,
        culture: "en-US",
        cultureScoped: true,
      }),
    ).toContain("culture=en-US");
    expect(
      buildKnowledgeInventoryQuery({
        siteRootKey,
        cultureScoped: true,
      }),
    ).toContain("cultureScoped=true");
  });

  it("polls extraction jobs until a terminal state without inventing percentages", async () => {
    const responses = ["Queued", "Running", "Completed"];
    let call = 0;
    const updates: string[] = [];
    const fetchImpl = vi.fn(async () => {
      const state = responses[Math.min(call, responses.length - 1)]!;
      call += 1;
      return jsonResponse({
        ...sampleJob(state),
        progress: {
          discovered: call,
          extracted: state === "Completed" ? 2 : 0,
          skipped: 0,
          failed: 0,
          truncated: 0,
          sourcesCompleted: state === "Completed" ? 1 : 0,
          sourcesFailed: 0,
        },
      });
    });

    const terminal = await pollKnowledgeExtractionJobUntilTerminal(
      profileId,
      jobId,
      auth,
      {
        initialDelayMs: 1,
        maxDelayMs: 2,
        maxAttempts: 10,
        onUpdate: (job) => updates.push(job.state),
      },
      fetchImpl as unknown as typeof fetch,
    );

    expect(terminal.state).toBe("Completed");
    expect(updates).toEqual(["Queued", "Running", "Completed"]);
    expect(JSON.stringify(terminal)).not.toMatch(/%|percent/i);
  });
});
