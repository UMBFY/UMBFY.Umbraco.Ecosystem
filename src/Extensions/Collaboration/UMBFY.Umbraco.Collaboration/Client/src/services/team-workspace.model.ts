import type { DiscussionTarget, InboxItem, InboxPage } from "./discussion-inbox.model.js";
import type { EditorialTask } from "./editorial-task.model.js";

export interface WorkspaceTask extends DiscussionTarget { task: EditorialTask }
export interface WorkspaceDiscussion extends DiscussionTarget { preview: string; authorName: string; status: string; updatedUtc: string }
export interface WorkspacePage<T> { items: T[]; hasMore: boolean }
export const WORKSPACE_PAGE_SIZE = 3;
export const WORKSPACE_QUERIES = {
  assigned: "umbfy/collaboration/tasks?scope=assigned&status=active&take=" + WORKSPACE_PAGE_SIZE,
  reviews: "umbfy/collaboration/tasks?scope=created&status=awaiting-review&take=" + WORKSPACE_PAGE_SIZE,
  discussions: "umbfy/collaboration/discussion-catalog?status=open&take=" + WORKSPACE_PAGE_SIZE,
  inbox: "umbfy/collaboration/inbox?take=" + WORKSPACE_PAGE_SIZE,
} as const;
export type WorkspaceQueue = keyof typeof WORKSPACE_QUERIES;
export type WorkspaceTaskFilter = { scope: "assigned" | "created"; status: "active" | "awaiting-review" };
export const WORKSPACE_TASK_FILTERS: Record<"assigned" | "reviews", WorkspaceTaskFilter> = {
  assigned: { scope: "assigned", status: "active" },
  reviews: { scope: "created", status: "awaiting-review" },
};
export type WorkspaceResult<T> = { state: "loading" } | { state: "error" } | { state: "ready"; page: WorkspacePage<T> };

export function inboxWorkspacePage(page: InboxPage): WorkspacePage<InboxItem> {
  return { items: page.items, hasMore: !!page.next };
}

/** The APIs deliberately return a bounded permission-filtered page, not a global total. */
export function workspaceCount(page: WorkspacePage<unknown>): string {
  return String(page.items.length) + (page.hasMore ? "+" : "");
}
