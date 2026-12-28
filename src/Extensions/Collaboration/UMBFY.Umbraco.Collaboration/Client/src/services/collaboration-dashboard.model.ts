export const DASHBOARD_VIEWS = ["overview", "inbox", "discussions", "tasks", "activity"] as const;
export type CollaborationDashboardView = typeof DASHBOARD_VIEWS[number];
export type CollaborationDashboardSection = "content" | "media";

export function dashboardView(hash: string): CollaborationDashboardView {
  return hash === "#activity" ? "activity" : hash === "#overview" ? "overview" : hash === "#inbox" ? "inbox" : hash === "#tasks" ? "tasks" : "discussions";
}

export function dashboardLink(section: CollaborationDashboardSection, view: CollaborationDashboardView): string {
  return "/umbraco/section/" + section + "/dashboard/collaboration-discussions#" + view;
}

export function legacyInboxRedirect(pathname: string, search: string): string | undefined {
  const match = /^\/umbraco\/section\/(content|media)\/dashboard\/collaboration-inbox\/?$/.exec(pathname);
  return match ? dashboardLink(match[1] as CollaborationDashboardSection, "inbox").split("#")[0] + search + "#inbox" : undefined;
}

export const DASHBOARD_LABELS: Record<CollaborationDashboardView, string> = {
  overview: "Overview", inbox: "Inbox", discussions: "Discussions", tasks: "Tasks", activity: "Activity",
};
