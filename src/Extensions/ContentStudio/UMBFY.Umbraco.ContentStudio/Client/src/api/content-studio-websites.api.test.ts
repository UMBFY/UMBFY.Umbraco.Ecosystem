import { describe, expect, it, vi } from "vitest";
import { fetchAuthorizedWebsiteRoots } from "./content-studio-websites.api.js";

const auth = async () => ({
  base: "https://host.test",
  token: async () => "tok",
  credentials: "include" as const,
});

describe("content-studio-websites.api", () => {
  it("lists authorized document roots with human-readable names", async () => {
    const fetchImpl = vi.fn(async (url: string) => {
      const u = String(url);
      if (u.includes("/tree/document/root")) {
        return new Response(
          JSON.stringify({
            total: 2,
            items: [
              {
                id: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
                isTrashed: false,
                variants: [{ name: "UMBFY Pilot" }],
              },
              {
                id: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
                isTrashed: false,
                variants: [{ name: "Harbour Hotel Pilot" }],
              },
            ],
          }),
          { status: 200, headers: { "Content-Type": "application/json" } },
        );
      }
      if (u.includes("/item/document?")) {
        return new Response(
          JSON.stringify([
            {
              id: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
              variants: [{ name: "UMBFY Pilot" }],
              urls: [{ url: "/" }],
            },
            {
              id: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
              variants: [{ name: "Harbour Hotel Pilot" }],
              urls: [{ url: "/harbour/" }],
            },
          ]),
          { status: 200, headers: { "Content-Type": "application/json" } },
        );
      }
      return new Response("", { status: 404 });
    });

    const result = await fetchAuthorizedWebsiteRoots(auth, undefined, fetchImpl as unknown as typeof fetch);
    expect(result.failed).toBe(false);
    expect(result.websites).toHaveLength(2);
    expect(result.websites[0]).toMatchObject({
      key: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
      name: "UMBFY Pilot",
      path: "/",
    });
    expect(result.websites[1].name).toBe("Harbour Hotel Pilot");
  });

  it("returns empty websites without failure for an empty installation", async () => {
    const fetchImpl = vi.fn(async () =>
      new Response(JSON.stringify({ total: 0, items: [] }), {
        status: 200,
        headers: { "Content-Type": "application/json" },
      }),
    );

    const result = await fetchAuthorizedWebsiteRoots(auth, undefined, fetchImpl as unknown as typeof fetch);
    expect(result.failed).toBe(false);
    expect(result.websites).toEqual([]);
  });

  it("marks failed when the tree API is unavailable", async () => {
    const fetchImpl = vi.fn(async () => new Response("", { status: 500 }));
    const result = await fetchAuthorizedWebsiteRoots(auth, undefined, fetchImpl as unknown as typeof fetch);
    expect(result.failed).toBe(true);
    expect(result.websites).toEqual([]);
  });

  it("excludes trashed and no-access roots", async () => {
    const fetchImpl = vi.fn(async (url: string) => {
      if (String(url).includes("/tree/document/root")) {
        return new Response(
          JSON.stringify({
            items: [
              { id: "ok-site", variants: [{ name: "OK" }], isTrashed: false },
              { id: "bin", variants: [{ name: "Recycle Bin" }], isTrashed: true },
              { id: "denied", variants: [{ name: "Secret" }], noAccess: true },
            ],
          }),
          { status: 200, headers: { "Content-Type": "application/json" } },
        );
      }
      return new Response("", { status: 404 });
    });

    const result = await fetchAuthorizedWebsiteRoots(auth, undefined, fetchImpl as unknown as typeof fetch);
    expect(result.websites.map((w) => w.key)).toEqual(["ok-site"]);
    expect(result.websites.map((w) => w.name)).not.toContain("Secret");
  });
});
