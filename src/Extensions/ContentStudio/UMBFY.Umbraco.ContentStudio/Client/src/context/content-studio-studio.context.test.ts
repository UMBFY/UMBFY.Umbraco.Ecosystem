import { describe, expect, it } from "vitest";
import {
  mergeAuthorizedWebsitesWithProfiles,
  pickAuthorizedCulture,
  pickAuthorizedKey,
  StudioScopeRegistry,
} from "./content-studio-studio.context.js";
import type {
  BusinessProfileView,
  BusinessSiteAssignmentView,
} from "../api/content-studio-business-profiles.api.js";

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
  it("does not cancel sibling scope signals until abortAll", () => {
    const registry = new StudioScopeRegistry();
    const first = registry.create();
    const second = registry.create();
    expect(first.aborted).toBe(false);
    expect(second.aborted).toBe(false);
    expect(registry.size).toBe(2);

    const third = registry.create();
    expect(first.aborted).toBe(false);
    expect(second.aborted).toBe(false);
    expect(third.aborted).toBe(false);

    registry.abortAll();
    expect(first.aborted).toBe(true);
    expect(second.aborted).toBe(true);
    expect(third.aborted).toBe(true);
    expect(registry.size).toBe(0);
  });
});
