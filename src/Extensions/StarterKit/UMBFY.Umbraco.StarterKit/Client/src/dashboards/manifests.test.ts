import { describe, expect, it } from "vitest";
import { dashboardManifests, DASHBOARD_COMPONENT_PLAYGROUND, DASHBOARD_STARTER_SITES } from "./manifests.js";

describe("starter kit dashboard manifests", () => {
  it("registers Starter Sites and Component Playground Content dashboards", () => {
    expect(dashboardManifests).toHaveLength(2);
    const dashboards = dashboardManifests as Array<UmbExtensionManifest & { conditions?: Array<{ alias: string; match: string }>; meta?: { pathname?: string } }>;
    const sites = dashboards.find((d) => d.alias === DASHBOARD_STARTER_SITES)!;
    const playground = dashboards.find((d) => d.alias === DASHBOARD_COMPONENT_PLAYGROUND)!;
    expect(sites.meta?.pathname).toBe("starter-sites");
    expect(playground.meta?.pathname).toBe("component-playground");
    expect(sites.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }]);
    expect(playground.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }]);
  });
});
