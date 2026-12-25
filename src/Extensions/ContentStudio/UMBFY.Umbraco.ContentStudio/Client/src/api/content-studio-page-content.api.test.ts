import { afterEach, describe, expect, it, vi } from "vitest";
import {
  approveGeneratedPicture,
  createPageDraft,
  fetchGeneratedPictureFile,
  fetchGeneratedPictures,
  fetchPageContent,
  fetchPagePictures,
  generatePicture,
  startPageContent,
} from "./content-studio-page-content.api.js";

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
    await fetchPagePictures("content", auth);
    const draft = {
      expectedRevision: 1,
      acceptedSectionIds: ["s1"],
      pictures: [{ sectionId: "s1", slot: "photo", mediaKey: "media", altText: "A workshop" }],
    };
    await createPageDraft("content", draft, auth);

    const calls = fetchMock.mock.calls.map(([url, init]) => `${init?.method ?? "GET"} ${String(url).split("/umbfy/")[1]}`);
    expect(calls).toEqual([
      "POST content-studio/page-content",
      "GET content-studio/page-content/content",
      "GET content-studio/page-content/content/pictures",
      "POST content-studio/page-content/content/create-draft",
    ]);
    expect(JSON.parse(String(fetchMock.mock.calls[3]?.[1]?.body))).toEqual(draft);
  });

  it("makes, shows and approves a picture with the user's sign-in", async () => {
    const fetchMock = vi.fn(async (_url: string, _init?: RequestInit) => new Response("{}", { status: 200 }));
    vi.stubGlobal("fetch", fetchMock);

    const request = { sectionId: "s1", slot: "photo", description: "A bicycle", idempotencyKey: "key" };
    await generatePicture("content", request, auth);
    await fetchGeneratedPictures("content", auth);
    expect((await fetchGeneratedPictureFile("content", "picture", auth)).size).toBe(2);
    await approveGeneratedPicture("content", "picture", auth);

    const calls = fetchMock.mock.calls.map(([url, init]) => `${init?.method ?? "GET"} ${String(url).split("/page-content/")[1]}`);
    expect(calls).toEqual([
      "POST content/generated-pictures",
      "GET content/generated-pictures",
      "GET content/generated-pictures/picture",
      "POST content/generated-pictures/picture/approve",
    ]);
    expect(JSON.parse(String(fetchMock.mock.calls[0]?.[1]?.body))).toEqual(request);
    expect(fetchMock.mock.calls[2]?.[1]?.headers).toMatchObject({ Authorization: "Bearer token" });
  });

  it("reports a picture that cannot be loaded", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => new Response("", { status: 404 })));
    await expect(fetchGeneratedPictureFile("content", "picture", auth)).rejects.toMatchObject({ status: 404 });
  });
});
