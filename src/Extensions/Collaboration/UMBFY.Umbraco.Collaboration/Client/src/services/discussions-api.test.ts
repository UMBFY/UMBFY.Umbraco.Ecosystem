import { afterEach, describe, expect, it, vi } from "vitest";
import { requestDiscussion, resourcePath } from "./discussions-api.js";

afterEach(() => vi.unstubAllGlobals());

describe("discussion API", () => {
  it("uses the resource-scoped route and current auth token", async () => {
    const fetchMock = vi.fn().mockResolvedValue({ ok: true, status: 200, json: async () => ({ items: [], total: 0 }) });
    vi.stubGlobal("fetch", fetchMock);
    const path = resourcePath("content", "abc");
    expect(path).toBe("umbfy/collaboration/discussions/content/abc");
    const data = await requestDiscussion<{ total: number }>({ token: async () => "test-token" }, path);
    expect(data.total).toBe(0);
    expect(fetchMock).toHaveBeenCalledWith("/umbraco/management/api/v1/" + path,
      expect.objectContaining({ headers: expect.objectContaining({ Authorization: "Bearer test-token" }), cache: "no-store" }));
  });

  it("never makes a request without an auth token", async () => {
    const fetchMock = vi.fn();
    vi.stubGlobal("fetch", fetchMock);
    await expect(requestDiscussion({ token: async () => undefined }, resourcePath("media", "abc")))
      .rejects.toMatchObject({ status: 401 });
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("does not parse error bodies or expose their text", async () => {
    const json = vi.fn();
    vi.stubGlobal("fetch", vi.fn().mockResolvedValue({ ok: false, status: 409, json }));
    await expect(requestDiscussion({ token: async () => "test-token" }, resourcePath("content", "abc"), "POST", { body: "draft" }))
      .rejects.toMatchObject({ status: 409 });
    expect(json).not.toHaveBeenCalled();
  });
});
