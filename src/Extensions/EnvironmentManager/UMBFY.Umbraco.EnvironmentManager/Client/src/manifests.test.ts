import { describe, expect, it } from "vitest";
import { manifests } from "./manifests.js";
import {
  UMBFY_EM_PRIMARY_NAV_ALIASES,
  UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS,
} from "./constants.js";

describe("manifests", () => {
  it("registers the Environment Manager section with custom host element", () => {
    const section = manifests.find((m) => m.alias === UMBFY_ENVIRONMENT_MANAGER_SECTION_ALIAS);
    expect(section?.type).toBe("section");
    expect(section?.element).toBeTypeOf("function");
  });

  it("keeps four primary operational destinations", () => {
    const aliases = manifests.map((m) => m.alias);
    for (const primary of UMBFY_EM_PRIMARY_NAV_ALIASES) {
      expect(aliases).toContain(primary);
    }
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.SyncDeploy");
    expect(aliases).toContain("UMBFY.EnvironmentManager.SectionView.Settings");
  });

  it("preserves legacy pathnames for bookmarks", () => {
    const pathnames = manifests
      .filter((m) => m.type === "sectionView")
      .map((m) => (m.meta as { pathname?: string }).pathname);
    expect(pathnames).toEqual(
      expect.arrayContaining([
        "overview",
        "environments",
        "sync-deploy",
        "activity",
        "compare",
        "deployments",
        "verification",
        "recovery",
        "setup",
        "bootstrap",
        "licensing",
        "settings",
        "snapshots",
      ]),
    );
  });

  it("registers Snapshots as a routable view outside the primary nav", () => {
    const snapshots = manifests.find((m) => m.alias === "UMBFY.EnvironmentManager.SectionView.Snapshots");
    expect(snapshots?.type).toBe("sectionView");
    expect((snapshots?.meta as { pathname?: string }).pathname).toBe("snapshots");
    expect(UMBFY_EM_PRIMARY_NAV_ALIASES).not.toContain("UMBFY.EnvironmentManager.SectionView.Snapshots");
  });

  it("registers environment, settings, details, activity, setup, and license modals", () => {
    const modals = manifests.filter((m) => m.type === "modal").map((m) => m.alias);
    expect(modals).toContain("UMBFY.EnvironmentManager.Modal.EnvironmentForm");
    expect(modals).toContain("UMBFY.EnvironmentManager.Modal.Settings");
    expect(modals).toContain("UMBFY.EnvironmentManager.Modal.EnvironmentDetails");
    expect(modals).toContain("UMBFY.EnvironmentManager.Modal.ActivityDetails");
    expect(modals).toContain("UMBFY.EnvironmentManager.Modal.SetupWizard");
    expect(modals).toContain("UMBFY.EnvironmentManager.Modal.LicenseActivate");
  });

  it("orders Sync & Deploy above Activity and Settings", () => {
    const views = manifests
      .filter((m) => m.type === "sectionView")
      .map((m) => ({ alias: m.alias, weight: m.weight ?? 0 }));
    const sync = views.find((v) => v.alias.endsWith(".SyncDeploy"))?.weight ?? 0;
    const activity = views.find((v) => v.alias.endsWith(".Activity"))?.weight ?? 0;
    const settings = views.find((v) => v.alias.endsWith(".Settings"))?.weight ?? 0;
    expect(sync).toBeGreaterThan(activity);
    expect(activity).toBeGreaterThan(settings);
  });

  it("does not register the legacy History alias as a separate nav item", () => {
    expect(manifests.some((m) => m.alias === "UMBFY.EnvironmentManager.SectionView.History")).toBe(false);
  });
});
