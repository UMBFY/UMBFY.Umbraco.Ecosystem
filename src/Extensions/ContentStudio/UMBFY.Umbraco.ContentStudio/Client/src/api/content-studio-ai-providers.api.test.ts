import { describe, expect, it, vi } from "vitest";
import { fetchAiProviders } from "./content-studio-ai-providers.api.js";

describe("fetchAiProviders", () => {
  it("returns empty providers payload", async () => {
    const body = { providers: [], rejected: [], installHint: "Install a provider" };
    const fetchImpl = vi.fn(async () => new Response(JSON.stringify(body), { status: 200 }));
    const result = await fetchAiProviders(
      async () => ({ token: async () => "t" }),
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(result.providers).toEqual([]);
    expect(result.installHint).toContain("Install");
  });
});
