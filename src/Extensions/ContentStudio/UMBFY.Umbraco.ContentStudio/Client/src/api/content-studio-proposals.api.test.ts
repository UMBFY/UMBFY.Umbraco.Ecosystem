import { describe, expect, it, vi } from "vitest";
import {
  acceptAllProposalItems,
  acceptProposalItem,
  fetchProposal,
  fetchProposals,
  proposalValueAsText,
  rejectProposal,
} from "./content-studio-proposals.api.js";

const proposal = {
  id: "11111111-1111-1111-1111-111111111111",
  jobId: "22222222-2222-2222-2222-222222222222",
  state: "ReadyForReview",
  revision: 1,
  siteRootKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001",
  contentKey: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0001",
  culture: "en",
  contentVersionId: "v1",
  schemaFingerprint: "fp",
  mappingRevision: 1,
  promptTemplateVersion: "v1",
  providerId: "fake",
  modelId: "demo",
  correlationId: "cccccccc-cccc-cccc-cccc-cccccccc0001",
  createdUtc: "2026-12-04T00:00:00Z",
  expiresUtc: "2026-12-34T00:00:00Z",
  requestedByPrincipalKey: "dddddddd-dddd-dddd-dddd-dddddddd0001",
  healthImpactNotes: [{ role: "pageHeading", propertyAlias: "pageTitle", note: "rule-level" }],
  items: [
    {
      id: "eeeeeeee-eeee-eeee-eeee-eeeeeeee0001",
      role: "pageHeading",
      propertyTypeKey: "ffffffff-ffff-ffff-ffff-ffffffffffff",
      propertyAlias: "pageTitle",
      culture: "en",
      editorKind: "ShortText",
      bindingFingerprint: "bf",
      beforeValueHash: "h",
      beforeValue: "Old",
      proposedValue: "<b>New</b>",
      itemState: "Pending",
      sortOrder: 0,
      canAccept: true,
      canReject: true,
      canClear: false,
    },
  ],
};

describe("content-studio-proposals.api", () => {
  it("lists and gets proposals", async () => {
    const fetchImpl = vi.fn(async (url: string) => {
      if (String(url).includes(proposal.id) && !String(url).includes("/accept")) {
        return new Response(JSON.stringify(proposal), { status: 200 });
      }
      return new Response(
        JSON.stringify({
          items: [
            {
              id: proposal.id,
              jobId: proposal.jobId,
              state: proposal.state,
              siteRootKey: proposal.siteRootKey,
              contentKey: proposal.contentKey,
              culture: proposal.culture,
              createdUtc: proposal.createdUtc,
              expiresUtc: proposal.expiresUtc,
              itemCount: 1,
              pendingCount: 1,
              acceptedCount: 0,
              rejectedCount: 0,
            },
          ],
          total: 1,
          skip: 0,
          take: 20,
        }),
        { status: 200 },
      );
    });
    const list = await fetchProposals(
      async () => ({ token: async () => "t" }),
      { state: "ReadyForReview" },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(list.total).toBe(1);
    const one = await fetchProposal(
      async () => ({ token: async () => "t" }),
      proposal.id,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(one.items[0]?.canAccept).toBe(true);
  });

  it("sends cultureScoped for invariant culture filter without dropping scope", async () => {
    const fetchImpl = vi.fn(async (url: string) => {
      expect(String(url)).toContain("cultureScoped=true");
      expect(String(url)).not.toMatch(/[?&]culture=/);
      return new Response(JSON.stringify({ items: [], total: 0, skip: 0, take: 20 }), { status: 200 });
    });
    await fetchProposals(
      async () => ({ token: async () => "t" }),
      { siteRootKey: proposal.siteRootKey, culture: "", cultureScoped: true },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(fetchImpl).toHaveBeenCalled();
  });

  it("sends culture and cultureScoped together for a selected culture", async () => {
    const fetchImpl = vi.fn(async (url: string) => {
      expect(String(url)).toContain("culture=en-US");
      expect(String(url)).toContain("cultureScoped=true");
      return new Response(JSON.stringify({ items: [], total: 0, skip: 0, take: 20 }), { status: 200 });
    });
    await fetchProposals(
      async () => ({ token: async () => "t" }),
      { culture: "en-US", cultureScoped: true },
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
  });

  it("posts decision actions with expectedRevision", async () => {
    const fetchImpl = vi.fn(async (_url: string, init?: RequestInit) => {
      expect(init?.method).toBe("POST");
      const body = JSON.parse(String(init?.body));
      expect(body.expectedRevision).toBe(1);
      return new Response(JSON.stringify({ ...proposal, state: "PartiallyAccepted", revision: 2 }), {
        status: 200,
      });
    });
    const accepted = await acceptProposalItem(
      async () => ({ token: async () => "t" }),
      proposal.id,
      proposal.items[0]!.id,
      1,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(accepted.revision).toBe(2);
    await acceptAllProposalItems(
      async () => ({ token: async () => "t" }),
      proposal.id,
      1,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    await rejectProposal(
      async () => ({ token: async () => "t" }),
      proposal.id,
      1,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
  });

  it("renders proposed rich text as textContent only", () => {
    expect(proposalValueAsText("<script>alert(1)</script><b>Safe</b>")).toBe("alert(1)Safe");
  });
});
