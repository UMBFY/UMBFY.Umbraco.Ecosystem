import { describe, expect, it } from "vitest";
import { manifests } from "./manifests.js";
import {
  UMBFY_EM_PRIMARY_NAV_ALIASES,
  UMBFY_SITE_TRANSFER_SECTION_ALIAS,
} from "./constants.js";

describe("manifests", () => {
  it("registers the Site Transfer section with custom host element", () => {
    const section = manifests.find((m) => m.alias === UMBFY_SITE_TRANSFER_SECTION_ALIAS);
    expect(section?.type).toBe("section");
    expect(section?.element).toBeTypeOf("function");
  });

  it("keeps four primary operational destinations", () => {
    const aliases = manifests.map((m) => m.alias);
    for (const primary of UMBFY_EM_PRIMARY_NAV_ALIASES) {
      expect(aliases).toContain(primary);
    }
    expect(aliases).toContain("UMBFY.SiteTransfer.SectionView.SyncDeploy");
    expect(aliases).toContain("UMBFY.SiteTransfer.SectionView.Settings");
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
      ]),
    );
  });

  it("registers environment, settings, details, activity, setup, and license modals", () => {
    const modals = manifests.filter((m) => m.type === "modal").map((m) => m.alias);
    expect(modals).toContain("UMBFY.SiteTransfer.Modal.EnvironmentForm");
    expect(modals).toContain("UMBFY.SiteTransfer.Modal.Settings");
    expect(modals).toContain("UMBFY.SiteTransfer.Modal.EnvironmentDetails");
    expect(modals).toContain("UMBFY.SiteTransfer.Modal.ActivityDetails");
    expect(modals).toContain("UMBFY.SiteTransfer.Modal.SetupWizard");
    expect(modals).toContain("UMBFY.SiteTransfer.Modal.LicenseActivate");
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

  it("offers every permission the server asks for to user groups", () => {
    const verbs = manifests
      .filter((m) => m.type === "entityUserPermission")
      .flatMap((m) => (m as unknown as { meta: { verbs: string[] } }).meta.verbs);
    expect(verbs.sort()).toEqual([
      "UMBFY.SiteTransfer.ApprovePromotion",
      "UMBFY.SiteTransfer.ExecutePromotion",
      "UMBFY.SiteTransfer.ManageEnvironments",
      "UMBFY.SiteTransfer.RecoverPromotion",
      "UMBFY.SiteTransfer.VerifyPromotion",
    ]);
  });

  it("does not register the legacy History alias as a separate nav item", () => {
    expect(manifests.some((m) => m.alias === "UMBFY.SiteTransfer.SectionView.History")).toBe(false);
  });

  it("joins the UMBFY section with pages that exist", () => {
    const navigation = manifests.find((m) => (m.type as string) === "umbfyPackageNavigation") as unknown as {
      meta: { section: string; items: Array<{ path: string; dashboard?: string }> };
    };
    expect(navigation.meta.items.length).toBeGreaterThan(0);
    for (const item of navigation.meta.items) {
      expect(manifests.some((m) => m.type === "sectionView" && `view/${m.meta.pathname}` === item.path)).toBe(true);
    }
    expect(navigation.meta.section).toBe(UMBFY_SITE_TRANSFER_SECTION_ALIAS);
  });
});
