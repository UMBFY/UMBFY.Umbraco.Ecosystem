import { describe, expect, it } from "vitest";
import { manifests } from "./manifests.js";
import { UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS } from "./constants.js";

describe("manifests", () => {
  it("registers the Environment Manager section and modernized IA views", () => {
    const aliases = manifests.map((m) => m.alias);
    expect(aliases).toContain(UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS);
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Overview");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Environments");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Compare");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Deployments");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Verification");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Recovery");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Activity");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Setup");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Bootstrap");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Licensing");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Settings");
  });

  it("orders primary workflow views above settings", () => {
    const views = manifests
      .filter((m) => m.type === "sectionView")
      .map((m) => ({ alias: m.alias, weight: m.weight ?? 0 }))
      .sort((a, b) => b.weight - a.weight);
    expect(views[0].alias).toBe("UMBFY.EnvironmentManager.SectionView.Overview");
    expect(views.find((v) => v.alias.endsWith(".Verification"))?.weight).toBeGreaterThan(
      views.find((v) => v.alias.endsWith(".Settings"))?.weight ?? 0,
    );
    expect(views.find((v) => v.alias.endsWith(".Activity"))?.weight).toBe(58);
    expect(views.find((v) => v.alias.endsWith(".Settings"))?.weight).toBeGreaterThan(
      views.find((v) => v.alias.endsWith(".Setup"))?.weight ?? 0,
    );
  });

  it("does not register the legacy History alias as a separate nav item", () => {
    expect(manifests.some((m) => m.alias === "UMBFY.EnvironmentManager.SectionView.History")).toBe(false);
  });
});
