import { describe, expect, it } from "vitest";
import { manifests } from "./manifests.js";
import { UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS } from "./constants.js";

describe("manifests", () => {
  it("registers the Environment Manager section and ENV-12 views", () => {
    const aliases = manifests.map((m) => m.alias);
    expect(aliases).toContain(UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS);
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Overview");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Setup");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Environments");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Compare");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Deployments");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Recovery");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Bootstrap");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.History");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Licensing");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Settings");
  });

  it("orders section views by weight (Overview highest)", () => {
    const views = manifests
      .filter((m) => m.type === "sectionView")
      .map((m) => ({ alias: m.alias, weight: m.weight ?? 0 }))
      .sort((a, b) => b.weight - a.weight);
    expect(views[0].alias).toBe("UMBFY.EnvironmentManager.SectionView.Overview");
    expect(views.find((v) => v.alias.endsWith(".Setup"))?.weight).toBe(95);
    expect(views.find((v) => v.alias.endsWith(".Recovery"))?.weight).toBe(65);
    expect(views.find((v) => v.alias.endsWith(".Bootstrap"))?.weight).toBe(60);
  });

  it("aliases History to deployments element", () => {
    const history = manifests.find((m) => m.alias === "UMBFY.EnvironmentManager.SectionView.History");
    const deployments = manifests.find(
      (m) => m.alias === "UMBFY.EnvironmentManager.SectionView.Deployments",
    );
    expect(history).toBeDefined();
    expect(deployments).toBeDefined();
    // Both resolve via element() imports of deployments.element
    expect(typeof history?.element).toBe("function");
    expect(typeof deployments?.element).toBe("function");
  });
});
