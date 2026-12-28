import { describe, expect, it } from "vitest";
import { manifests as bundleManifests } from "./bundle.manifests.js";
import { HEADER_APP_ALIAS, manifests } from "./manifests.js";

describe("Collaboration manifests", () => {
  it("exports header app and workspace resource trackers", () => {
    expect(bundleManifests.length).toBeGreaterThanOrEqual(1);
    expect(manifests.some((m) => m.type === "headerApp" && m.alias === HEADER_APP_ALIAS)).toBe(
      true,
    );
    const header = manifests.find((m) => m.alias === HEADER_APP_ALIAS);
    expect(header?.weight).toBe(850);
    expect(manifests.filter((m) => m.type === "workspaceContext")).toHaveLength(6);
    expect(manifests.filter((m) => m.type === "workspaceView" && m.alias.includes("Discussions"))).toHaveLength(2);
    expect(manifests.filter((m) => m.type === "dashboard")).toHaveLength(2);
    expect(manifests.filter((m) => m.type === "dashboard" && m.alias.includes("Inbox"))).toHaveLength(0);
    expect(manifests.filter(m => m.type === "headerApp").map(m => m.alias)).toEqual([HEADER_APP_ALIAS]);
    expect(manifests.filter(m => m.type === "dashboard" && m.alias.includes("Catalog"))).toHaveLength(2);
    expect(manifests.some(m => m.type === "modal" && m.alias === "UMBFY.Collaboration.DiscussionDetails")).toBe(true);
    expect(manifests.some(m => m.type === "modal" && m.alias === "UMBFY.Collaboration.NotificationPreferences")).toBe(true);
    expect(manifests.some(m => m.type === "modal" && m.alias === "UMBFY.Collaboration.EditorialTask")).toBe(true);
    expect(manifests.some(m => m.type === "blockAction" && m.alias === "UMBFY.Collaboration.BlockDiscussionAction")).toBe(true);
    expect(manifests.every((m) => m.alias.startsWith("UMBFY.Collaboration."))).toBe(true);
  });
});
