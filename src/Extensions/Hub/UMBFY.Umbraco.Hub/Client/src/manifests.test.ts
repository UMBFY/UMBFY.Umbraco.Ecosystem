import { describe, expect, it } from "vitest";
import { manifests } from "./manifests.js";
import { UMBFY_HUB_SECTION_ALIAS } from "./constants.js";

describe("UMBFY Hub manifests", () => {
  it("registers the UMBFY section and navigation views", () => {
    const section = manifests.find((manifest) => manifest.type === "section");
    expect(section?.alias).toBe(UMBFY_HUB_SECTION_ALIAS);

    const views = manifests.filter((manifest) => manifest.type === "sectionView");
    expect(views.map((view) => view.alias)).toEqual([
      "UMBFY.Hub.SectionView.Overview",
      "UMBFY.Hub.SectionView.Packages",
      "UMBFY.Hub.SectionView.Licences",
      "UMBFY.Hub.SectionView.Configuration",
      "UMBFY.Hub.SectionView.Support",
    ]);

    for (const view of views) {
      const condition = (view.conditions ?? [])[0] as { match?: string } | undefined;
      expect(condition?.match).toBe(UMBFY_HUB_SECTION_ALIAS);
    }
  });

  it("shows the header app only to users who may open the UMBFY section", () => {
    const header = manifests.find((manifest) => manifest.type === "headerApp");
    expect(header?.alias).toBe("UMBFY.Hub.HeaderApp");
    const condition = (header?.conditions ?? [])[0] as { alias?: string; match?: string } | undefined;
    expect(condition).toEqual({ alias: "Umb.Condition.SectionUserPermission", match: UMBFY_HUB_SECTION_ALIAS });
  });

  it("keeps About inside Settings rather than as its own view", () => {
    expect(manifests.some((manifest) => manifest.alias === "UMBFY.Hub.SectionView.About")).toBe(false);
  });

  it("registers exactly one Support sectionView", () => {
    const supportViews = manifests.filter(
      (manifest) =>
        manifest.type === "sectionView" && manifest.alias === "UMBFY.Hub.SectionView.Support",
    );
    expect(supportViews).toHaveLength(1);
  });

  it("uses a custom Hub section element for branded toolbar logo", () => {
    const section = manifests.find((manifest) => manifest.type === "section");
    expect(section?.element).toBeTypeOf("function");
  });

  it("does not hard-code package product names in manifests", () => {
    const serialized = JSON.stringify(manifests);
    expect(serialized).not.toContain("Content Guard");
    expect(serialized).not.toContain("Media Order");
    expect(serialized).not.toContain("Collaboration");
  });
});
