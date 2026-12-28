import { describe, expect, it } from "vitest";
import {
  mergeAuthorizedWebsitesWithProfiles,
  pickAuthorizedCulture,
  pickAuthorizedKey,
  StudioScopeRegistry,
} from "./content-studio-studio.context.js";
import { loadStudioBootstrap, type StudioBootstrapSources } from "./studio-bootstrap.js";
import type {
  BusinessProfileView,
  BusinessSiteAssignmentView,
} from "../api/content-studio-business-profiles.api.js";
import type { ContentStudioAuthConfig } from "../api/content-studio-http.js";

function assignment(siteRootKey: string): BusinessSiteAssignmentView {
  return {
    id: `a-${siteRootKey}`,
    profileId: "p1",
    siteRootKey,
    revision: 1,
    updatedUtc: "2026-01-01T00:00:00Z",
    updatedBy: "tests",
  };
}

function profile(
  id: string,
  displayName: string,
  siteRootKeys: string[],
  status: BusinessProfileView["status"] = "Active",
): BusinessProfileView {
  return {
    id,
    displayName,
    status,
    business: {} as BusinessProfileView["business"],
    brand: {} as BusinessProfileView["brand"],
    revision: 1,
    createdUtc: "2026-01-01T00:00:00Z",
    createdBy: "tests",
    updatedUtc: "2026-01-01T00:00:00Z",
    updatedBy: "tests",
    assignments: siteRootKeys.map(assignment),
  };
}

const authConfig: ContentStudioAuthConfig = {
  base: "",
  credentials: "include",
  token: async () => "test",
};

function delay<T>(ms: number, value: T, signal?: AbortSignal): Promise<T> {
  return new Promise((resolve, reject) => {
    if (signal?.aborted) {
      reject(new DOMException("Aborted", "AbortError"));
      return;
    }
    const timer = setTimeout(() => resolve(value), ms);
    signal?.addEventListener(
      "abort",
      () => {
        clearTimeout(timer);
        reject(new DOMException("Aborted", "AbortError"));
      },
      { once: true },
    );
  });
}

function instantSources(overrides: Partial<StudioBootstrapSources> = {}): StudioBootstrapSources {
  return {
    fetchAuthorizedWebsiteRoots: async () => ({
      failed: false,
      websites: [
        { key: "site-a", name: "Pilot A" },
        { key: "site-b", name: "Pilot B" },
      ],
    }),
    fetchBusinessProfiles: async () => [profile("p1", "Agency", ["site-a"])],
    fetchBusinessProfileCapabilities: async () => ({
      canManageBusinessProfiles: true,
      canManageBrandGuidelines: true,
      canManageKnowledgeSources: true,
      canRunBusinessDiscovery: false,
      canReviewBusinessSuggestions: false,
    }),
    fetchAiConnections: async () => [
      {
        id: "c1",
        providerId: "pilot",
        providerInstalled: true,
        displayName: "Pilot",
        enabled: true,
        endpointHost: "127.0.0.1",
        endpointBaseUrl: "http://127.0.0.1",
        modelId: "pilot",
        authenticationMode: "none",
        settings: {},
        credentialState: "none",
        status: "Ready",
        siteScopeKey: "",
        revision: 1,
        createdUtc: "2026-01-01T00:00:00Z",
        createdBy: "tests",
        updatedUtc: "2026-01-01T00:00:00Z",
        updatedBy: "tests",
      },
    ],
    fetchContentStudioLanguagesResult: async () => ({
      failed: false,
      languages: [
        { isoCode: "en-US", name: "English (United States)", isDefault: true },
        { isoCode: "en-GB", name: "English (United Kingdom)" },
      ],
    }),
    ...overrides,
  };
}

describe("Studio website merge + selection", () => {
  it("lists authorized roots with no business profiles (fresh install)", () => {
    const merged = mergeAuthorizedWebsitesWithProfiles(
      [{ key: "site-a", name: "Pilot A", path: "/" }],
      [],
    );
    expect(merged).toEqual([
      { key: "site-a", name: "Pilot A", path: "/", profileId: undefined, profileName: undefined },
    ]);
  });

  it("enriches authorized roots with assigned profiles when available", () => {
    const merged = mergeAuthorizedWebsitesWithProfiles(
      [
        { key: "site-a", name: "Pilot A" },
        { key: "site-b", name: "Pilot B" },
      ],
      [profile("p1", "Agency", ["site-a"])],
    );
    expect(merged[0].profileName).toBe("Agency");
    expect(merged[1].profileId).toBeUndefined();
  });

  it("never invents websites from unbrowsable profile assignments", () => {
    const merged = mergeAuthorizedWebsitesWithProfiles(
      [{ key: "site-a", name: "Pilot A" }],
      [profile("p2", "Hidden", ["site-secret"])],
    );
    expect(merged).toHaveLength(1);
    expect(merged.map((m) => m.key)).not.toContain("site-secret");
    expect(merged.map((m) => m.profileName)).not.toContain("Hidden");
  });

  it("keeps unassigned authorized websites selectable", () => {
    const merged = mergeAuthorizedWebsitesWithProfiles(
      [
        { key: "assigned", name: "Assigned" },
        { key: "unassigned", name: "Unassigned" },
      ],
      [profile("p1", "Only A", ["assigned"])],
    );
    expect(merged.find((m) => m.key === "unassigned")).toMatchObject({
      name: "Unassigned",
      profileId: undefined,
    });
  });

  it("ignores archived profiles when enriching", () => {
    const merged = mergeAuthorizedWebsitesWithProfiles(
      [{ key: "site-a", name: "Pilot A" }],
      [profile("p-arch", "Old", ["site-a"], "Archived")],
    );
    expect(merged[0].profileId).toBeUndefined();
  });

  it("picks preferred website only when still authorized", () => {
    const options = [{ key: "a" }, { key: "b" }];
    expect(pickAuthorizedKey(options, "b")).toBe("b");
    expect(pickAuthorizedKey(options, "missing")).toBe("a");
    expect(pickAuthorizedKey([], "a")).toBeUndefined();
  });

  it("picks preferred culture only when still authorized", () => {
    const cultures = [
      { isoCode: "en-GB" },
      { isoCode: "en-US", isDefault: true },
    ];
    expect(pickAuthorizedCulture(cultures, "en-GB")).toBe("en-GB");
    expect(pickAuthorizedCulture(cultures, "da-DK")).toBe("en-US");
    expect(pickAuthorizedCulture([], "en-US")).toBeUndefined();
  });
});

describe("StudioScopeRegistry", () => {
  it("shares one AbortSignal per generation and releases on rotate", () => {
    const registry = new StudioScopeRegistry();
    const first = registry.create();
    const second = registry.create();
    expect(first).toBe(second);
    expect(first.aborted).toBe(false);
    expect(registry.size).toBe(1);

    registry.rotate();
    expect(first.aborted).toBe(true);
    expect(registry.size).toBe(1);

    const next = registry.create();
    expect(next.aborted).toBe(false);
    expect(next).not.toBe(first);

    registry.abortAll();
    expect(next.aborted).toBe(true);
    expect(registry.size).toBe(0);
  });
});

describe("loadStudioBootstrap race + failed vs empty", () => {
  it("keeps latest culture when culture changes during a delayed website refresh", async () => {
    let preferredSite = "site-a";
    let preferredCulture = "en-US";
    const abort = new AbortController();

    const pending = loadStudioBootstrap({
      getConfig: async () => authConfig,
      signal: abort.signal,
      readPreferredSite: () => preferredSite,
      readPreferredCulture: () => preferredCulture,
      sources: instantSources({
        fetchAuthorizedWebsiteRoots: async (_cfg, signal) =>
          delay(
            40,
            {
              failed: false,
              websites: [
                { key: "site-a", name: "Pilot A" },
                { key: "site-b", name: "Pilot B" },
              ],
            },
            signal,
          ),
      }),
    });

    // Simulate selectWebsite already chosen, then culture change mid-refresh.
    preferredSite = "site-b";
    preferredCulture = "en-GB";

    const result = await pending;
    expect(result).toBeDefined();
    expect(result!.selectedSiteRootKey).toBe("site-b");
    expect(result!.selectedCulture).toBe("en-GB");
    expect(result!.selectedWebsite?.name).toBe("Pilot B");
    expect(abort.signal.aborted).toBe(false);
  });

  it("abandons stale refresh when AbortSignal fires before completion", async () => {
    const abort = new AbortController();
    let preferredCulture = "en-US";

    const pending = loadStudioBootstrap({
      getConfig: async () => authConfig,
      signal: abort.signal,
      readPreferredSite: () => "site-a",
      readPreferredCulture: () => preferredCulture,
      sources: instantSources({
        fetchAuthorizedWebsiteRoots: async (_cfg, signal) =>
          delay(60, { failed: false, websites: [{ key: "site-a", name: "Pilot A" }] }, signal),
      }),
    });

    preferredCulture = "en-GB";
    abort.abort();

    const abandoned = await pending;
    expect(abandoned).toBeUndefined();
  });

  it("does not let an aborted older refresh overwrite a completed newer selection", async () => {
    const older = new AbortController();
    const newer = new AbortController();
    let preferredSite = "site-a";
    let preferredCulture = "en-US";
    let applied: { site?: string; culture?: string } | undefined;

    const olderPending = loadStudioBootstrap({
      getConfig: async () => authConfig,
      signal: older.signal,
      readPreferredSite: () => preferredSite,
      readPreferredCulture: () => preferredCulture,
      sources: instantSources({
        fetchAuthorizedWebsiteRoots: async (_cfg, signal) =>
          delay(80, { failed: false, websites: [{ key: "site-a", name: "Stale A" }] }, signal),
        fetchBusinessProfiles: async () => [],
        fetchAiConnections: async () => [],
      }),
    }).then((result) => {
      if (result && !older.signal.aborted) {
        applied = { site: result.selectedSiteRootKey, culture: result.selectedCulture };
      }
      return result;
    });

    preferredSite = "site-b";
    preferredCulture = "en-GB";
    older.abort();

    const newerResult = await loadStudioBootstrap({
      getConfig: async () => authConfig,
      signal: newer.signal,
      readPreferredSite: () => preferredSite,
      readPreferredCulture: () => preferredCulture,
      sources: instantSources({
        fetchAuthorizedWebsiteRoots: async () => ({
          failed: false,
          websites: [
            { key: "site-a", name: "Pilot A" },
            { key: "site-b", name: "Pilot B" },
          ],
        }),
        fetchBusinessProfiles: async () => [],
        fetchAiConnections: async () => [],
      }),
    });

    expect(newerResult?.selectedSiteRootKey).toBe("site-b");
    expect(newerResult?.selectedCulture).toBe("en-GB");
    expect(newerResult?.aiReady).toBe(false);
    expect(newerResult?.aiConnectionsFailed).toBe(false);

    const olderResult = await olderPending;
    expect(olderResult).toBeUndefined();
    expect(applied).toBeUndefined();
  });

  it("marks profile / capabilities / AI failures distinctly from empty results", async () => {
    const failed = await loadStudioBootstrap({
      getConfig: async () => authConfig,
      signal: new AbortController().signal,
      readPreferredSite: () => "site-a",
      readPreferredCulture: () => "en-US",
      sources: instantSources({
        fetchBusinessProfiles: async () => {
          throw new Error("profiles down");
        },
        fetchBusinessProfileCapabilities: async () => {
          throw new Error("capabilities down");
        },
        fetchAiConnections: async () => {
          throw new Error("ai down");
        },
      }),
    });

    expect(failed).toMatchObject({
      profilesFailed: true,
      capabilitiesFailed: true,
      aiConnectionsFailed: true,
      aiReady: false,
      assignedProfile: undefined,
      aiConnections: [],
    });

    const empty = await loadStudioBootstrap({
      getConfig: async () => authConfig,
      signal: new AbortController().signal,
      readPreferredSite: () => "site-a",
      readPreferredCulture: () => "en-US",
      sources: instantSources({
        fetchBusinessProfiles: async () => [],
        fetchAiConnections: async () => [],
      }),
    });

    expect(empty).toMatchObject({
      profilesFailed: false,
      capabilitiesFailed: false,
      aiConnectionsFailed: false,
      aiReady: false,
      assignedProfile: undefined,
      aiConnections: [],
    });
  });
});
