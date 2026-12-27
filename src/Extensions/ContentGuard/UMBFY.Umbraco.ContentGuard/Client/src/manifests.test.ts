import { describe, expect, it } from "vitest";
import { manifests } from "./manifests.js";

describe("Content Guard manifests", () => {
  it("registers dashboard, localization, Where Used, and Impact workspace views", () => {
    expect(manifests.some((m) => m.alias === "UMBFY.ContentGuard.Dashboard")).toBe(true);
    expect(manifests.some((m) => m.alias === "UMBFY.ContentGuard.Localization.En")).toBe(true);
    expect(
      manifests.some((m) => m.alias === "UMBFY.ContentGuard.WorkspaceView.Document.WhereUsed"),
    ).toBe(true);
    expect(
      manifests.some((m) => m.alias === "UMBFY.ContentGuard.WorkspaceView.Media.WhereUsed"),
    ).toBe(true);
    expect(
      manifests.some((m) => m.alias === "UMBFY.ContentGuard.WorkspaceView.Document.Impact"),
    ).toBe(true);
    expect(
      manifests.some((m) => m.alias === "UMBFY.ContentGuard.WorkspaceView.Media.Impact"),
    ).toBe(true);
  });

  it("binds Where Used views to document and media workspaces", () => {
    const documentView = manifests.find(
      (m) => m.alias === "UMBFY.ContentGuard.WorkspaceView.Document.WhereUsed",
    );
    const mediaView = manifests.find(
      (m) => m.alias === "UMBFY.ContentGuard.WorkspaceView.Media.WhereUsed",
    );

    expect(documentView?.type).toBe("workspaceView");
    expect(mediaView?.type).toBe("workspaceView");
    expect(JSON.stringify(documentView?.conditions)).toContain("Umb.Workspace.Document");
    expect(JSON.stringify(mediaView?.conditions)).toContain("Umb.Workspace.Media");
  });

  it("binds Impact views to document and media workspaces", () => {
    const documentView = manifests.find(
      (m) => m.alias === "UMBFY.ContentGuard.WorkspaceView.Document.Impact",
    );
    const mediaView = manifests.find(
      (m) => m.alias === "UMBFY.ContentGuard.WorkspaceView.Media.Impact",
    );

    expect(documentView?.type).toBe("workspaceView");
    expect(mediaView?.type).toBe("workspaceView");
    expect(documentView?.meta).toMatchObject({ pathname: "impact" });
    expect(mediaView?.meta).toMatchObject({ pathname: "impact" });
    expect(JSON.stringify(documentView?.conditions)).toContain("Umb.Workspace.Document");
    expect(JSON.stringify(mediaView?.conditions)).toContain("Umb.Workspace.Media");
  });

  it("registers Safe Delete modal and trash entity actions", () => {
    expect(manifests.some((m) => m.alias === "UMBFY.ContentGuard.Modal.SafeDeleteConfirm")).toBe(
      true,
    );
    expect(
      manifests.some((m) => m.alias === "UMBFY.ContentGuard.EntityAction.Document.SafeDeleteTrash"),
    ).toBe(true);
    expect(
      manifests.some((m) => m.alias === "UMBFY.ContentGuard.EntityAction.Media.SafeDeleteTrash"),
    ).toBe(true);
  });

  it("registers Publish Guard modal and publish actions", () => {
    expect(
      manifests.some((m) => m.alias === "UMBFY.ContentGuard.Modal.PublishGuardConfirm"),
    ).toBe(true);
    expect(
      manifests.some((m) => m.alias === "UMBFY.ContentGuard.EntityAction.Document.PublishGuard"),
    ).toBe(true);
    expect(
      manifests.some(
        (m) => m.alias === "UMBFY.ContentGuard.WorkspaceAction.Document.SaveAndPublish",
      ),
    ).toBe(true);
  });

  it("joins the UMBFY section with pages that exist", () => {
    const navigation = manifests.find((m) => (m.type as string) === "umbfyPackageNavigation") as unknown as {
      meta: { section: string; items: Array<{ path: string; dashboard?: string }> };
    };
    expect(navigation.meta.items.length).toBeGreaterThan(0);
    for (const item of navigation.meta.items) {
      const page = manifests.find((m) => m.alias === item.dashboard);
      expect(page?.type).toBe("dashboard");
      // The section the dashboard is in is the permission.
      expect((page?.conditions as Array<{ match?: string }>)[0].match).toBe(navigation.meta.section);
    }
  });
});
