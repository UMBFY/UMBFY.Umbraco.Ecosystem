import { describe, expect, it, vi, beforeEach, afterEach } from "vitest";
import {
  fetchHubPackage,
  fetchHubPackages,
  fetchHubSummary,
  normalizePackage,
} from "./hub.api.js";

describe("hub.api", () => {
  const originalFetch = globalThis.fetch;

  beforeEach(() => {
    globalThis.fetch = vi.fn();
  });

  afterEach(() => {
    globalThis.fetch = originalFetch;
  });

  it("fetches packages with bearer auth", async () => {
    (globalThis.fetch as ReturnType<typeof vi.fn>).mockResolvedValue({
      ok: true,
      json: async () => ({ items: [], total: 0 }),
    });

    const result = await fetchHubPackages(async () => ({
      base: "https://example.test",
      token: async () => "token-1",
      credentials: "include",
    }));

    expect(result.total).toBe(0);
    expect(globalThis.fetch).toHaveBeenCalledWith(
      "https://example.test/umbraco/management/api/v1/umbfy/hub/packages",
      expect.objectContaining({
        method: "GET",
        credentials: "include",
        headers: expect.objectContaining({
          Authorization: "Bearer token-1",
        }),
      }),
    );
  });

  it("encodes package ids and surfaces http errors", async () => {
    (globalThis.fetch as ReturnType<typeof vi.fn>).mockResolvedValue({
      ok: false,
      status: 404,
    });

    await expect(
      fetchHubPackage(async () => ({ token: async () => "t" }), "UMBFY.Umbraco.MediaOrder"),
    ).rejects.toMatchObject({ status: 404 });

    expect(globalThis.fetch).toHaveBeenCalledWith(
      expect.stringContaining("/packages/UMBFY.Umbraco.MediaOrder"),
      expect.any(Object),
    );
  });

  it("fetches hub summary", async () => {
    (globalThis.fetch as ReturnType<typeof vi.fn>).mockResolvedValue({
      ok: true,
      json: async () => ({
        hubVersion: "0.1.0",
        installedPackageCount: 3,
        activePackageCount: 3,
        warningPackageCount: 0,
        errorPackageCount: 0,
        disabledPackageCount: 0,
      }),
    });

    const summary = await fetchHubSummary(async () => ({ token: async () => "t" }));
    expect(summary.hubVersion).toBe("0.1.0");
    expect(summary.installedPackageCount).toBe(3);
  });

  it("normalizes package payloads", () => {
    const pkg = normalizePackage({
      Id: "UMBFY.Umbraco.ContentGuard",
      Name: "Content Guard",
      Description: "Protect content",
      Version: "1.0.0",
      DocumentationUrl: "https://docs.umbfy.com/content-guard/",
      Status: "Active",
      Capabilities: ["Documentation"],
    });

    expect(pkg.id).toBe("UMBFY.Umbraco.ContentGuard");
    expect(pkg.documentationUrl).toBe("https://docs.umbfy.com/content-guard/");
    expect(pkg.capabilities).toEqual(["Documentation"]);
  });
});
