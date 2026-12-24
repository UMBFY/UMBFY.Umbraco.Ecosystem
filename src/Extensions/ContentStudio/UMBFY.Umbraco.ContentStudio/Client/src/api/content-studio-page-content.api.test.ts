import { afterEach, describe, expect, it, vi } from "vitest";
import { createPageDraft, fetchPageContent, startPageContent } from "./content-studio-page-content.api.js";

const auth = async () => ({ base: "https://example.test", token: async () => "token", credentials: "include" as const });

describe("content-studio-page-content.api", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("starts, reads and creates through the page-content routes", async () => {
    const fetchMock = vi.fn(async (_url: string, _init?: RequestInit) => new Response("{}", { status: 200 }));
    vi.stubGlobal("fetch", fetchMock);

    await startPageContent(
      { planProposalId: "plan", expectedPlanRevision: 3, idempotencyKey: "key", confirmationBound: "bound" },
      auth,
    );
    await fetchPageContent("content", auth);
    await createPageDraft("content", { expectedRevision: 1, acceptedSectionIds: ["s1"] }, auth);

    const calls = fetchMock.mock.calls.map(([url, init]) => `${init?.method ?? "GET"} ${String(url).split("/umbfy/")[1]}`);
    expect(calls).toEqual([
      "POST content-studio/page-content",
      "GET content-studio/page-content/content",
      "POST content-studio/page-content/content/create-draft",
    ]);
    expect(JSON.parse(String(fetchMock.mock.calls[2]?.[1]?.body))).toEqual({ expectedRevision: 1, acceptedSectionIds: ["s1"] });
  });
});
