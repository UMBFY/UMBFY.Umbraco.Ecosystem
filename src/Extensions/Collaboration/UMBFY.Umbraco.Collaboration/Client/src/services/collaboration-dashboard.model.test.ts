import { describe, expect, it } from "vitest";
import { DASHBOARD_VIEWS, dashboardLink, dashboardView, legacyInboxRedirect } from "./collaboration-dashboard.model.js";

describe("Collaboration dashboard navigation", () => {
  it("has five stable views and keeps the discussions default for existing catalog URLs", () => {
    expect(DASHBOARD_VIEWS).toEqual(["overview", "inbox", "discussions", "tasks", "activity"]);
    expect(dashboardView("")).toBe("discussions");
    expect(dashboardView("#other")).toBe("discussions");
    for (const view of DASHBOARD_VIEWS) expect(dashboardView("#" + view)).toBe(view);
  });
  it("uses one dashboard per content/media section and redirects old inbox bookmarks", () => {
    for (const section of ["content", "media"] as const) {
      expect(dashboardLink(section, "tasks")).toBe("/umbraco/section/" + section + "/dashboard/collaboration-discussions#tasks");
      expect(legacyInboxRedirect("/umbraco/section/" + section + "/dashboard/collaboration-inbox", ""))
        .toBe(dashboardLink(section, "inbox"));
      expect(legacyInboxRedirect("/umbraco/section/" + section + "/dashboard/collaboration-inbox/", "?example=1"))
        .toBe("/umbraco/section/" + section + "/dashboard/collaboration-discussions?example=1#inbox");
    }
    expect(legacyInboxRedirect("/umbraco/section/content/workspace/document/edit/collaboration-inbox", "")).toBeUndefined();
    expect(legacyInboxRedirect("/umbraco/section/settings/dashboard/collaboration-inbox", "")).toBeUndefined();
    expect(legacyInboxRedirect("/umbraco/section/content/dashboard/collaboration-discussions", "")).toBeUndefined();
  });
});
