import { describe, expect, it } from "vitest";
import {
  dashboardManifests,
  DASHBOARD_FORM_SUBMISSIONS,
  DASHBOARD_GETTING_STARTED,
  DASHBOARD_INSTALLATION,
  DASHBOARD_LICENCE,
  DASHBOARD_STARTER_SITES,
  NAVIGATION,
  WORKSPACE_DESIGNS_GALLERY,
  WORKSPACE_INSTAGRAM,
} from "./manifests.js";

describe("starter kit dashboard manifests", () => {
  it("registers Getting Started, Starter Sites, Designs gallery, and Instagram", () => {
    expect(dashboardManifests).toHaveLength(8);
    const entries = dashboardManifests as Array<UmbExtensionManifest & { conditions?: Array<{ alias: string; match: string }>; meta?: { pathname?: string } }>;
    const gettingStarted = entries.find((d) => d.alias === DASHBOARD_GETTING_STARTED)!;
    const sites = entries.find((d) => d.alias === DASHBOARD_STARTER_SITES)!;
    const gallery = entries.find((d) => d.alias === WORKSPACE_DESIGNS_GALLERY)!;
    const instagram = entries.find((d) => d.alias === WORKSPACE_INSTAGRAM)!;
    expect(gettingStarted.meta?.pathname).toBe("getting-started");
    expect(gettingStarted.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }]);
    expect(sites.meta?.pathname).toBe("starter-sites");
    expect(sites.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }]);
    expect(gallery.type).toBe("workspaceView");
    expect(gallery.meta?.pathname).toBe("themes");
    expect(gallery.conditions).toEqual([{ alias: "Umb.Condition.WorkspaceContentTypeAlias", match: "umbfyDesignsFolder" }]);
    expect(instagram.type).toBe("workspaceView");
    expect(instagram.meta?.pathname).toBe("instagram");
    expect(instagram.conditions).toEqual([{ alias: "Umb.Condition.WorkspaceContentTypeAlias", match: "umbfySiteConfig" }]);
  });

  it("offers its management pages to the UMBFY section, each with a registered dashboard", () => {
    const entries = dashboardManifests as unknown as Array<{ type: string; alias: string; meta: { section?: string; items?: Array<{ dashboard: string; requiresSection?: string }> }; conditions?: Array<{ match: string }> }>;
    const navigation = entries.find((d) => d.alias === NAVIGATION)!;
    expect(navigation.type).toBe("umbfyPackageNavigation");
    expect(navigation.meta.section).toBe("Umb.Section.Content");
    expect(navigation.meta.items!.map((i) => i.dashboard)).toEqual([DASHBOARD_FORM_SUBMISSIONS, DASHBOARD_LICENCE, DASHBOARD_INSTALLATION]);
    for (const item of navigation.meta.items!) {
      const dashboard = entries.find((d) => d.type === "dashboard" && d.alias === item.dashboard);
      // Without the UMBFY section the page is a tab of the section it needs.
      expect(dashboard?.conditions?.[0].match).toBe(item.requiresSection ?? navigation.meta.section);
    }
  });
});
