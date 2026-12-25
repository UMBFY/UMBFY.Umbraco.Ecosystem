import { describe, expect, it, vi } from "vitest";
import {
  archiveBusinessProfile,
  assignBusinessProfileSite,
  createBusinessProfile,
  emptyBrandDocument,
  emptyBusinessDocument,
  fetchBusinessProfileCapabilities,
  fetchBusinessProfiles,
  profileCompleteness,
  updateBusinessProfile,
  type BusinessProfileView,
} from "./content-studio-business-profiles.api.js";
import { ContentStudioRequestError } from "./content-studio-http.js";

const auth = async () => ({
  base: "https://host.test",
  token: async () => "tok",
  credentials: "include" as const,
});

function jsonResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json" },
  });
}

describe("content-studio-business-profiles.api", () => {
  it("lists profiles with the Management API path", async () => {
    const fetchImpl = vi.fn(async () => jsonResponse([]));
    await fetchBusinessProfiles(auth, undefined, fetchImpl as unknown as typeof fetch);
    expect(fetchImpl).toHaveBeenCalledWith(
      "https://host.test/umbraco/management/api/v1/umbfy/content-studio/business-profiles",
      expect.objectContaining({ method: "GET" }),
    );
  });

  it("fetches fail-closed capability flags from /capabilities", async () => {
    const fetchImpl = vi.fn(async () =>
      jsonResponse({
        canManageBusinessProfiles: true,
        canManageBrandGuidelines: false,
        canManageKnowledgeSources: false,
        canRunBusinessDiscovery: true,
        canReviewBusinessSuggestions: false,
      }),
    );
    const caps = await fetchBusinessProfileCapabilities(auth, undefined, fetchImpl as unknown as typeof fetch);
    expect(fetchImpl).toHaveBeenCalledWith(
      "https://host.test/umbraco/management/api/v1/umbfy/content-studio/business-profiles/capabilities",
      expect.objectContaining({ method: "GET" }),
    );
    expect(caps).toEqual({
      canManageBusinessProfiles: true,
      canManageBrandGuidelines: false,
      canManageKnowledgeSources: false,
      canRunBusinessDiscovery: true,
      canReviewBusinessSuggestions: false,
    });
  });

  it("creates and updates with expected revision payloads", async () => {
    const fetchImpl = vi
      .fn()
      .mockResolvedValueOnce(
        jsonResponse({
          id: "11111111-1111-1111-1111-111111111111",
          displayName: "Acme",
          status: "Draft",
          business: emptyBusinessDocument(),
          brand: emptyBrandDocument(),
          revision: 1,
          createdUtc: "2026-01-01T00:00:00Z",
          createdBy: "22222222-2222-2222-2222-222222222222",
          updatedUtc: "2026-01-01T00:00:00Z",
          updatedBy: "22222222-2222-2222-2222-222222222222",
          assignments: [],
        }),
      )
      .mockResolvedValueOnce(
        jsonResponse({
          id: "11111111-1111-1111-1111-111111111111",
          displayName: "Acme Agency",
          status: "Active",
          business: emptyBusinessDocument(),
          brand: emptyBrandDocument(),
          revision: 2,
          createdUtc: "2026-01-01T00:00:00Z",
          createdBy: "22222222-2222-2222-2222-222222222222",
          updatedUtc: "2026-01-01T00:00:00Z",
          updatedBy: "22222222-2222-2222-2222-222222222222",
          assignments: [],
        }),
      );

    await createBusinessProfile({ displayName: "Acme", status: "Draft" }, auth, undefined, fetchImpl as unknown as typeof fetch);
    await updateBusinessProfile(
      "11111111-1111-1111-1111-111111111111",
      { displayName: "Acme Agency", status: "Active", expectedRevision: 1 },
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );

    const createBody = JSON.parse((fetchImpl.mock.calls[0][1] as RequestInit).body as string);
    expect(createBody.displayName).toBe("Acme");
    const updateBody = JSON.parse((fetchImpl.mock.calls[1][1] as RequestInit).body as string);
    expect(updateBody.expectedRevision).toBe(1);
  });

  it("surfaces 403 and 409 as ContentStudioRequestError", async () => {
    const forbidden = vi.fn(async () => new Response("", { status: 403 }));
    await expect(
      fetchBusinessProfiles(auth, undefined, forbidden as unknown as typeof fetch),
    ).rejects.toMatchObject({ status: 403 } satisfies Partial<ContentStudioRequestError>);

    const conflict = vi.fn(async () => new Response("", { status: 409 }));
    await expect(
      archiveBusinessProfile(
        "11111111-1111-1111-1111-111111111111",
        1,
        auth,
        undefined,
        conflict as unknown as typeof fetch,
      ),
    ).rejects.toMatchObject({ status: 409 });
  });

  it("posts assignment replace with expectedExistingAssignmentRevision", async () => {
    const fetchImpl = vi.fn(async () =>
      jsonResponse({
        id: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
        profileId: "11111111-1111-1111-1111-111111111111",
        siteRootKey: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
        revision: 2,
        updatedUtc: "2026-01-01T00:00:00Z",
        updatedBy: "22222222-2222-2222-2222-222222222222",
      }),
    );
    await assignBusinessProfileSite(
      "11111111-1111-1111-1111-111111111111",
      {
        siteRootKey: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
        expectedExistingAssignmentRevision: 1,
      },
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    const body = JSON.parse((fetchImpl.mock.calls[0][1] as RequestInit).body as string);
    expect(body.expectedExistingAssignmentRevision).toBe(1);
  });

  it("computes deterministic completeness without inventing AI scores", () => {
    const sparse: BusinessProfileView = {
      id: "1",
      displayName: "Sparse",
      status: "Draft",
      business: emptyBusinessDocument(),
      brand: emptyBrandDocument(),
      revision: 1,
      createdUtc: "",
      createdBy: "",
      updatedUtc: "",
      updatedBy: "",
      assignments: [],
    };
    const result = profileCompleteness(sparse);
    expect(result.filled).toEqual([]);
    expect(result.missing.length).toBeGreaterThan(5);
    expect(result.missing).toContain("Company name");
  });
});
