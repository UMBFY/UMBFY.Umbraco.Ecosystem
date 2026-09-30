import { describe, expect, it } from "vitest";
import { manifests } from "./manifests.js";
import { UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS } from "./constants.js";

describe("manifests", () => {
  it("registers the Environment Manager section and foundation views", () => {
    const aliases = manifests.map((m) => m.alias);
    expect(aliases).toContain(UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS);
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Overview");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Environments");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Compare");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Deployments");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.History");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Settings");
  });
});
