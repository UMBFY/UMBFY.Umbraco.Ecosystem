export const DASHBOARD_VIEWS = ["inbox", "discussions", "tasks"] as const;
export type CollaborationDashboardView = typeof DASHBOARD_VIEWS[number];
export type CollaborationDashboardSection = "content" | "media";

export function dashboardView(hash: string): CollaborationDashboardView {
  return hash === "#inbox" ? "inbox" : hash === "#tasks" ? "tasks" : "discussions";
}

export function dashboardLink(section: CollaborationDashboardSection, view: CollaborationDashboardView): string {
  return "/umbraco/section/" + section + "/dashboard/collaboration-discussions#" + view;
}

export function legacyInboxRedirect(pathname: string, search: string): string | undefined {
  const match = /^\/umbraco\/section\/(content|media)\/dashboard\/collaboration-inbox\/?$/.exec(pathname);
  return match ? dashboardLink(match[1] as CollaborationDashboardSection, "inbox").split("#")[0] + search + "#inbox" : undefined;
}
