import { afterEach, describe, expect, it, vi } from "vitest";
import { applyTranslation, fetchTranslation, previewTranslation, startTranslation } from "./content-studio-translations.api.js";

const auth = async () => ({ base: "https://example.test", token: async () => "token", credentials: "include" as const });

describe("content-studio-translations.api", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("previews, starts, reads and applies through the translations routes", async () => {
    const fetchMock = vi.fn(async (_url: string, _init?: RequestInit) => new Response("{}", { status: 200 }));
    vi.stubGlobal("fetch", fetchMock);
    const request = {
      siteRootKey: "site",
      contentKey: "page",
      sourceCulture: "en-US",
      targetCulture: "da-DK",
      providerConnectionId: "connection",
      replaceExisting: false,
    };

    await previewTranslation(request, auth);
    await startTranslation({ ...request, confirmationBound: "bound", idempotencyKey: "key" }, auth);
    await fetchTranslation("made", auth);
    await applyTranslation("made", { expectedRevision: 1, acceptedTextIds: ["title"] }, auth);

    const calls = fetchMock.mock.calls.map(([url, init]) => `${init?.method ?? "GET"} ${String(url).split("/umbfy/")[1]}`);
    expect(calls).toEqual([
      "POST content-studio/translations/preview",
      "POST content-studio/translations",
      "GET content-studio/translations/made",
      "POST content-studio/translations/made/apply",
    ]);
    expect(JSON.parse(String(fetchMock.mock.calls[3]?.[1]?.body))).toEqual({ expectedRevision: 1, acceptedTextIds: ["title"] });
  });
});
