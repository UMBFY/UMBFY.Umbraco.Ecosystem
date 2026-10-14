import { describe, expect, it } from "vitest";
import { dashboardManifests, DASHBOARD_STARTER_SITES } from "./manifests.js";

describe("starter sites dashboard manifest", () => {
  it("registers one Content-section dashboard", () => {
    expect(dashboardManifests).toHaveLength(1);
    const [dashboard] = dashboardManifests as Array<UmbExtensionManifest & { conditions?: Array<{ alias: string; match: string }>; meta?: { pathname?: string } }>;
    expect(dashboard.alias).toBe(DASHBOARD_STARTER_SITES);
    expect(dashboard.type).toBe("dashboard");
    expect(dashboard.meta?.pathname).toBe("starter-sites");
    expect(dashboard.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }]);
  });
});
