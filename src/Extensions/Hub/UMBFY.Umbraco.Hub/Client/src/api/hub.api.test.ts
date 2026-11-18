import { describe, expect, it, vi, beforeEach, afterEach } from "vitest";
import {
  describeUpdateStatus,
  fetchHubConfiguration,
  fetchHubConfigurationList,
  fetchHubPackage,
  fetchHubPackages,
  fetchHubSummary,
  normalizePackage,
  saveHubConfiguration,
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

  it("fetches and saves configuration", async () => {
    (globalThis.fetch as ReturnType<typeof vi.fn>)
      .mockResolvedValueOnce({
        ok: true,
        json: async () => ({
          items: [{ packageId: "UMBFY.Umbraco.MediaOrder", name: "Media Order", canConfigure: true }],
          total: 1,
        }),
      })
      .mockResolvedValueOnce({
        ok: true,
        json: async () => ({
          packageId: "UMBFY.Umbraco.MediaOrder",
          title: "Media Order",
          canConfigure: true,
          categories: [],
          values: { maxPageSize: 50 },
        }),
      })
      .mockResolvedValueOnce({
        ok: true,
        json: async () => ({
          packageId: "UMBFY.Umbraco.MediaOrder",
          title: "Media Order",
          canConfigure: true,
          categories: [],
          values: { maxPageSize: 25 },
        }),
      });

    const list = await fetchHubConfigurationList(async () => ({ token: async () => "t" }));
    expect(list.total).toBe(1);

    const detail = await fetchHubConfiguration(
      async () => ({ token: async () => "t" }),
      "UMBFY.Umbraco.MediaOrder",
    );
    expect(detail.values.maxPageSize).toBe(50);

    const saved = await saveHubConfiguration(
      async () => ({ token: async () => "t" }),
      "UMBFY.Umbraco.MediaOrder",
      { maxPageSize: 25 },
    );
    expect(saved.values.maxPageSize).toBe(25);
    expect(globalThis.fetch).toHaveBeenLastCalledWith(
      expect.stringContaining("/configuration/UMBFY.Umbraco.MediaOrder"),
      expect.objectContaining({
        method: "PUT",
        body: JSON.stringify({ values: { maxPageSize: 25 } }),
      }),
    );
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

  it("fetches support options and submits feedback", async () => {
    (globalThis.fetch as ReturnType<typeof vi.fn>)
      .mockResolvedValueOnce({
        ok: true,
        json: async () => ({
          packages: [{ packageId: "UMBFY.Umbraco.MediaOrder", name: "Media Order", diagnosticsAvailable: true }],
          feedbackTypes: ["Bug"],
          severities: ["Low"],
          categories: ["Other"],
          canSubmitFeedback: true,
          canViewSubmissions: true,
          canIncludeDiagnostics: true,
          availableActions: ["ReportIssue"],
        }),
      })
      .mockResolvedValueOnce({
        ok: true,
        json: async () => ({
          id: "11111111-1111-1111-1111-111111111111",
          type: "Bug",
          title: "Crash",
          description: "Boom",
          status: "SubmittedLocally",
          createdUtc: "2026-01-01T00:00:00Z",
          includeDiagnostics: false,
          submissionMode: "LocalOnly",
        }),
      })
      .mockResolvedValueOnce({
        ok: true,
        json: async () => ({
          packageId: "UMBFY.Umbraco.MediaOrder",
          notRated: false,
          stars: 5,
        }),
      });

    const { fetchHubSupportOptions, submitHubFeedback, saveHubRating } = await import("./hub.api.js");

    const options = await fetchHubSupportOptions(async () => ({ token: async () => "t" }));
    expect(options.canSubmitFeedback).toBe(true);

    const feedback = await submitHubFeedback(async () => ({ token: async () => "t" }), {
      type: "Bug",
      title: "Crash",
      description: "Boom",
      stepsToReproduce: "1",
      severity: "High",
    });
    expect(feedback.status).toBe("SubmittedLocally");

    const rating = await saveHubRating(
      async () => ({ token: async () => "t" }),
      "UMBFY.Umbraco.MediaOrder",
      5,
    );
    expect(rating.stars).toBe(5);
  });
});

describe("describeUpdateStatus", () => {
  it("turns portal statuses into words", () => {
    expect(describeUpdateStatus("PackageNotRegistered")).toBe("Not listed in the UMBFY portal yet");
    expect(describeUpdateStatus("Current")).toBe("Up to date");
    expect(describeUpdateStatus(null)).toBe("Unknown");
    expect(describeUpdateStatus("SomethingNew")).toBe("Something New");
  });
});
