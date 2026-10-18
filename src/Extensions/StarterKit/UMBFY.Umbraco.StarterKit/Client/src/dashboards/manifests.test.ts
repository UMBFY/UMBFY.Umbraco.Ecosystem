import { describe, expect, it } from "vitest";
import {
  dashboardManifests,
  DASHBOARD_COMPONENT_PLAYGROUND,
  DASHBOARD_STARTER_SITES,
  WORKSPACE_DESIGNS_GALLERY,
} from "./manifests.js";

describe("starter kit dashboard manifests", () => {
  it("registers Starter Sites, Component Playground, and Designs gallery", () => {
    expect(dashboardManifests).toHaveLength(3);
    const entries = dashboardManifests as Array<UmbExtensionManifest & { conditions?: Array<{ alias: string; match: string }>; meta?: { pathname?: string } }>;
    const sites = entries.find((d) => d.alias === DASHBOARD_STARTER_SITES)!;
    const playground = entries.find((d) => d.alias === DASHBOARD_COMPONENT_PLAYGROUND)!;
    const gallery = entries.find((d) => d.alias === WORKSPACE_DESIGNS_GALLERY)!;
    expect(sites.meta?.pathname).toBe("starter-sites");
    expect(playground.meta?.pathname).toBe("component-playground");
    expect(sites.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }]);
    expect(playground.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }]);
    expect(gallery.type).toBe("workspaceView");
    expect(gallery.meta?.pathname).toBe("themes");
    expect(gallery.conditions).toEqual([{ alias: "Umb.Condition.WorkspaceContentTypeAlias", match: "umbfyDesignsFolder" }]);
  });
});
