import { describe, expect, it, vi } from "vitest";
import {
  applyAcceptedBusinessDiscovery,
  applyBusinessDiscoveryDecisions,
  buildBusinessDiscoveryProposalQuery,
  cancelBusinessDiscoveryJob,
  fetchBusinessDiscoveryJob,
  fetchBusinessDiscoveryProposal,
  fetchBusinessDiscoveryProposals,
  fetchBusinessDiscoveryScopes,
  isBulkAcceptEligibleSuggestion,
  isReviewableDiscoveryProposalState,
  isTerminalDiscoveryJobState,
  pollBusinessDiscoveryJobUntilTerminal,
  preflightBusinessDiscovery,
  startBusinessDiscovery,
} from "./content-studio-business-discovery.api.js";
import { ContentStudioRequestError } from "./content-studio-http.js";

const auth = async () => ({
  base: "https://host.test",
  token: async () => "tok",
  credentials: "include" as const,
});

const profileId = "11111111-1111-1111-1111-111111111111";
const jobId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
const proposalId = "dddddddd-dddd-dddd-dddd-dddddddddddd";
const siteRootKey = "cccccccc-cccc-cccc-cccc-cccccccccccc";
const connectionId = "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee";

function jsonResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

function sampleJob(state = "Queued") {
  return {
    id: jobId,
    state,
    revision: 1,
    siteRootKey,
    contentKey: "00000000-0000-0000-0000-000000000000",
    culture: "en-US",
    scopeKind: "business-discovery",
    jobType: "business-discovery",
    requestedRoles: [],
    requestedByPrincipalKey: "22222222-2222-2222-2222-222222222222",
    providerConnectionId: connectionId,
    providerId: "openai",
    modelId: "gpt-4o-mini",
    idempotencyKey: "idem",
    attemptCount: 1,
    maxAttempts: 3,
    cancelRequested: false,
    estimatedUsage: 0,
    actualUsage: 0,
    usageEstimated: true,
    correlationId: "corr",
    proposalId,
    createdUtc: "2026-01-01T00:00:00Z",
    expiresUtc: "2026-01-02T00:00:00Z",
  };
}

describe("content-studio-business-discovery.api", () => {
  it("gets discovery scopes under the profile route", async () => {
    const fetchImpl = vi.fn(async () => jsonResponse(["company", "brand-voice"]));
    const scopes = await fetchBusinessDiscoveryScopes(
      profileId,
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(fetchImpl).toHaveBeenCalledWith(
      `https://host.test/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileId}/discovery/scopes`,
      expect.objectContaining({ method: "GET" }),
    );
    expect(scopes).toEqual(["company", "brand-voice"]);
  });

  it("posts preflight and start under discovery routes", async () => {
    const fetchImpl = vi
      .fn()
      .mockResolvedValueOnce(
        jsonResponse({
          canStart: true,
          blockers: [],
          warnings: [],
          selectedSourceCount: 2,
          estimatedContextChars: 4000,
          estimatedTokens: 1000,
          includedCategories: ["company"],
          excludedSources: [],
          requiresConsent: true,
          consentCategoriesRequired: ["business-profile"],
        }),
      )
      .mockResolvedValueOnce(jsonResponse(sampleJob(), 201));

    const body = {
      profileId,
      siteRootKey,
      culture: "en-US",
      scopes: ["company"],
      providerConnectionId: connectionId,
      includeCurrentDocuments: true,
    };
    await preflightBusinessDiscovery(profileId, body, auth, undefined, fetchImpl as unknown as typeof fetch);
    await startBusinessDiscovery(
      profileId,
      { ...body, expectedProfileRevision: 3, consentAcknowledged: true },
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );

    expect(fetchImpl.mock.calls[0][0]).toContain(`/discovery/preflight`);
    expect(fetchImpl.mock.calls[1][0]).toContain(`/discovery/start`);
    const startBody = JSON.parse((fetchImpl.mock.calls[1][1] as RequestInit).body as string);
    expect(startBody.expectedProfileRevision).toBe(3);
    expect(startBody.consentAcknowledged).toBe(true);
  });

  it("gets, cancels jobs and polls until terminal without inventing percentages", async () => {
    const states = ["Queued", "Running", "Completed"];
    let call = 0;
    const fetchImpl = vi.fn(async (url: string) => {
      if (String(url).includes("/cancel")) {
        return jsonResponse(sampleJob("Cancelled"));
      }
      const state = states[Math.min(call, states.length - 1)]!;
      call += 1;
      return jsonResponse(sampleJob(state));
    });

    await fetchBusinessDiscoveryJob(profileId, jobId, auth, undefined, fetchImpl as unknown as typeof fetch);
    await cancelBusinessDiscoveryJob(profileId, jobId, auth, undefined, fetchImpl as unknown as typeof fetch);

    const terminal = await pollBusinessDiscoveryJobUntilTerminal(
      profileId,
      jobId,
      auth,
      { initialDelayMs: 1, maxDelayMs: 2, maxAttempts: 10 },
      fetchImpl as unknown as typeof fetch,
    );
    expect(terminal.state).toBe("Completed");
    expect(JSON.stringify(terminal)).not.toMatch(/%|percent/i);
    expect(fetchImpl.mock.calls.some((c) => String(c[0]).includes(`/jobs/${jobId}/cancel`))).toBe(true);
  });

  it("lists and loads proposals with query params", async () => {
    const fetchImpl = vi
      .fn()
      .mockResolvedValueOnce(jsonResponse({ items: [], total: 0, skip: 0, take: 20 }))
      .mockResolvedValueOnce(
        jsonResponse({
          id: proposalId,
          jobId,
          profileId,
          state: "ReadyForReview",
          revision: 1,
          siteRootKey,
          culture: "en-US",
          scopes: ["company"],
          suggestions: [],
          createdUtc: "2026-01-01T00:00:00Z",
          expiresUtc: "2026-01-02T00:00:00Z",
          canDecide: true,
        }),
      );

    await fetchBusinessDiscoveryProposals(
      profileId,
      { state: "ReadyForReview", skip: 5, take: 10 },
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    await fetchBusinessDiscoveryProposal(
      profileId,
      proposalId,
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );

    const listUrl = String(fetchImpl.mock.calls[0][0]);
    expect(listUrl).toContain(`/discovery/proposals?`);
    expect(listUrl).toContain("state=ReadyForReview");
    expect(listUrl).toContain("skip=5");
    expect(listUrl).toContain("take=10");
    expect(String(fetchImpl.mock.calls[1][0])).toContain(`/proposals/${proposalId}`);
  });

  it("posts decisions and apply routes", async () => {
    const proposal = {
      id: proposalId,
      jobId,
      profileId,
      state: "PartiallyAccepted",
      revision: 2,
      siteRootKey,
      culture: "en-US",
      scopes: ["company"],
      suggestions: [],
      createdUtc: "2026-01-01T00:00:00Z",
      expiresUtc: "2026-01-02T00:00:00Z",
      canDecide: true,
    };
    const fetchImpl = vi
      .fn()
      .mockResolvedValueOnce(jsonResponse(proposal))
      .mockResolvedValueOnce(jsonResponse({ ...proposal, state: "Applied", revision: 3 }));

    await applyBusinessDiscoveryDecisions(
      profileId,
      proposalId,
      { expectedRevision: 1, decisions: [{ itemId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", decision: "accept" }] },
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    await applyAcceptedBusinessDiscovery(
      profileId,
      proposalId,
      { expectedRevision: 2, expectedProfileRevision: 4 },
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );

    expect(fetchImpl.mock.calls[0][0]).toContain(`/proposals/${proposalId}/decisions`);
    expect(fetchImpl.mock.calls[1][0]).toContain(`/proposals/${proposalId}/apply`);
  });

  it("surfaces 403 as ContentStudioRequestError", async () => {
    const forbidden = vi.fn(async () => new Response("", { status: 403 }));
    await expect(
      fetchBusinessDiscoveryScopes(profileId, auth, undefined, forbidden as unknown as typeof fetch),
    ).rejects.toMatchObject({ status: 403 } satisfies Partial<ContentStudioRequestError>);
  });

  it("classifies reviewable states and bulk-accept eligibility", () => {
    expect(isReviewableDiscoveryProposalState("ReadyForReview")).toBe(true);
    expect(isReviewableDiscoveryProposalState("Applied")).toBe(false);
    expect(isTerminalDiscoveryJobState("Failed")).toBe(true);
    expect(
      isBulkAcceptEligibleSuggestion({
        evidenceClass: "SourceSupported",
        validationStatus: "valid",
        reviewStatus: "Pending",
      }),
    ).toBe(true);
    expect(
      isBulkAcceptEligibleSuggestion({
        evidenceClass: "Inferred",
        validationStatus: "valid",
        reviewStatus: "Pending",
      }),
    ).toBe(false);
  });

  it("builds proposal query strings consistently", () => {
    expect(buildBusinessDiscoveryProposalQuery({ skip: 0, take: 20 })).toBe("?skip=0&take=20");
    expect(buildBusinessDiscoveryProposalQuery({ state: "ReadyForReview" })).toContain("state=ReadyForReview");
    expect(buildBusinessDiscoveryProposalQuery({ siteRootKey })).toContain(`siteRootKey=${siteRootKey}`);
    expect(
      buildBusinessDiscoveryProposalQuery({ culture: "", cultureScoped: true }),
    ).toContain("cultureScoped=true");
    expect(buildBusinessDiscoveryProposalQuery({ culture: "", cultureScoped: true })).not.toContain("culture=");
    expect(
      buildBusinessDiscoveryProposalQuery({ culture: "en-US", cultureScoped: true }),
    ).toContain("culture=en-US");
  });

  it("lists proposals with cultureScoped query params", async () => {
    const fetchImpl = vi.fn(async (url: string) => {
      expect(String(url)).toContain(`siteRootKey=${siteRootKey}`);
      expect(String(url)).toContain("culture=en-US");
      expect(String(url)).toContain("cultureScoped=true");
      return jsonResponse({ items: [], total: 0, skip: 0, take: 20 });
    });
    await fetchBusinessDiscoveryProposals(
      profileId,
      { siteRootKey, culture: "en-US", cultureScoped: true },
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
  });
});