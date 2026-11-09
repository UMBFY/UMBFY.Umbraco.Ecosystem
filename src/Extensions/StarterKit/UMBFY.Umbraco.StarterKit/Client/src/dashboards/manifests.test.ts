import { describe, expect, it } from "vitest";
import {
  dashboardManifests,
  DASHBOARD_COMPONENT_PLAYGROUND,
  DASHBOARD_GETTING_STARTED,
  DASHBOARD_STARTER_SITES,
  WORKSPACE_DESIGNS_GALLERY,
  WORKSPACE_INSTAGRAM,
} from "./manifests.js";

describe("starter kit dashboard manifests", () => {
  it("registers Getting Started, Starter Sites, Component Playground, Designs gallery, and Instagram", () => {
    expect(dashboardManifests).toHaveLength(5);
    const entries = dashboardManifests as Array<UmbExtensionManifest & { conditions?: Array<{ alias: string; match: string }>; meta?: { pathname?: string } }>;
    const gettingStarted = entries.find((d) => d.alias === DASHBOARD_GETTING_STARTED)!;
    const sites = entries.find((d) => d.alias === DASHBOARD_STARTER_SITES)!;
    const playground = entries.find((d) => d.alias === DASHBOARD_COMPONENT_PLAYGROUND)!;
    const gallery = entries.find((d) => d.alias === WORKSPACE_DESIGNS_GALLERY)!;
    const instagram = entries.find((d) => d.alias === WORKSPACE_INSTAGRAM)!;
    expect(gettingStarted.meta?.pathname).toBe("getting-started");
    expect(gettingStarted.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }]);
    expect(sites.meta?.pathname).toBe("starter-sites");
    expect(playground.meta?.pathname).toBe("component-playground");
    expect(sites.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }]);
    expect(playground.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }]);
    expect(gallery.type).toBe("workspaceView");
    expect(gallery.meta?.pathname).toBe("themes");
    expect(gallery.conditions).toEqual([{ alias: "Umb.Condition.WorkspaceContentTypeAlias", match: "umbfyDesignsFolder" }]);
    expect(instagram.type).toBe("workspaceView");
    expect(instagram.meta?.pathname).toBe("instagram");
    expect(instagram.conditions).toEqual([{ alias: "Umb.Condition.WorkspaceContentTypeAlias", match: "umbfySiteConfig" }]);
  });
});
