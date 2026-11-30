import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { describe, expect, it } from "vitest";
import { manifests as bundleManifests } from "./bundle.manifests.js";
import { CONTENT_STUDIO_DASHBOARD_ALIAS, CONTENT_STUDIO_LOCALIZATION_ALIAS } from "./constants.js";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");

describe("Content Studio manifests", () => {
  it("bundle registers exactly the localization and one dashboard", () => {
    expect(bundleManifests.map((m) => m.alias).sort()).toEqual(
      [CONTENT_STUDIO_DASHBOARD_ALIAS, CONTENT_STUDIO_LOCALIZATION_ALIAS].sort(),
    );
  });

  it("uses the package alias prefix for every extension", () => {
    for (const manifest of bundleManifests) {
      expect(manifest.alias.startsWith("Umbfy.ContentStudio.")).toBe(true);
    }
  });

  it("shows the dashboard in the Content section only", () => {
    const dashboard = bundleManifests.find((m) => m.alias === CONTENT_STUDIO_DASHBOARD_ALIAS);
    expect(dashboard?.type).toBe("dashboard");
    expect(dashboard?.conditions).toEqual([{ alias: "Umb.Condition.SectionAlias", match: "Umb.Section.Content" }]);
    expect(dashboard?.meta).toMatchObject({ pathname: "content-studio", label: "#contentStudio_dashboardLabel" });
  });

  it("dashboard element declares default and element exports for the extension loader", () => {
    const source = readFileSync(join(root, "src/components/content-studio-dashboard.element.ts"), "utf8");
    expect(source).toMatch(/export default \w+/);
    expect(source).toMatch(/export \{ \w+ as element \}/);
  });

  it("backoffice manifest loads the built bundle from the package's App_Plugins folder", () => {
    const pkg = JSON.parse(readFileSync(join(root, "public/umbraco-package.json"), "utf8")) as {
      id: string;
      extensions: Array<{ type: string; js: string }>;
    };
    expect(pkg.id).toBe("UMBFY.Umbraco.ContentStudio");
    expect(pkg.extensions).toEqual([
      expect.objectContaining({ type: "bundle", js: "/App_Plugins/UMBFY.ContentStudio/umbfy-content-studio.js" }),
    ]);
  });
});
