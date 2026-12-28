import { describe, expect, it, vi } from "vitest";
import { resolveDocumentLabels, resolveMediaLabels } from "./content-studio-entity-labels.js";

const auth = async () => ({
  base: "https://host.test",
  token: async () => "tok",
  credentials: "include" as const,
});

describe("content-studio-entity-labels", () => {
  it("maps document item names via Umbraco item/document endpoint", async () => {
    const fetchImpl = vi.fn(async (url: string) => {
      if (String(url).includes("/item/document?")) {
        return new Response(
          JSON.stringify([
            { id: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", variants: [{ name: "Home" }] },
            { id: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb", variants: [{ name: "About" }] },
          ]),
          { status: 200, headers: { "Content-Type": "application/json" } },
        );
      }
      return new Response("", { status: 404 });
    });

    const map = await resolveDocumentLabels(
      ["aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"],
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );

    expect(String(fetchImpl.mock.calls[0][0])).toContain(
      "/umbraco/management/api/v1/item/document?id=aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa&id=bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
    );
    expect(map["aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"].name).toBe("Home");
    expect(map["bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"].name).toBe("About");
  });

  it("falls back to document GET when item endpoints are unavailable", async () => {
    const fetchImpl = vi.fn(async (url: string) => {
      const u = String(url);
      if (u.includes("/item/document?") || u.includes("/document/item?")) {
        return new Response("", { status: 404 });
      }
      if (u.endsWith("/document/aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")) {
        return new Response(
          JSON.stringify({
            id: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
            variants: [{ name: "UMBFY Pilot" }],
            urls: [{ url: "/" }],
          }),
          { status: 200, headers: { "Content-Type": "application/json" } },
        );
      }
      return new Response("", { status: 404 });
    });

    const map = await resolveDocumentLabels(
      ["aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"],
      auth,
      undefined,
      fetchImpl as unknown as typeof fetch,
    );

    expect(map["aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"].name).toBe("UMBFY Pilot");
    expect(map["aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"].path).toBe("/");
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
