import { describe, expect, it, vi } from "vitest";
import { resolveDocumentLabels, resolveMediaLabels } from "./content-studio-entity-labels.js";

const auth = async () => ({
  base: "https://host.test",
  token: async () => "tok",
  credentials: "include" as const,
});

describe("content-studio-entity-labels", () => {
  it("maps document item names and repeats id query params", async () => {
    const fetchImpl = vi.fn(async () =>
      new Response(
        JSON.stringify([
          { id: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", variants: [{ name: "Home" }] },
          { id: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb", variants: [{ name: "About" }] },
        ]),
        { status: 200, headers: { "Content-Type": "application/json" } },
      ),
    );

    const map = await resolveDocumentLabels(
      ["aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"],
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );

    expect(fetchImpl.mock.calls[0][0]).toContain(
      "/umbraco/management/api/v1/document/item?id=aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa&id=bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
    );
    expect(map["aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"].name).toBe("Home");
    expect(map["bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"].name).toBe("About");
  });

  it("fails soft to GUID short form when the request fails", async () => {
    const fetchImpl = vi.fn(async () => new Response("", { status: 500 }));
    const map = await resolveMediaLabels(
      ["cccccccc-cccc-cccc-cccc-cccccccccccc"],
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );
    expect(map["cccccccc-cccc-cccc-cccc-cccccccccccc"].name).toBe("cccccccc");
  });
});
