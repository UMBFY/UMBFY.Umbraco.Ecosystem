import { describe, expect, it } from "vitest";
import { WORKSPACE_QUERIES, WORKSPACE_TASK_FILTERS, inboxWorkspacePage, workspaceCount } from "./team-workspace.model.js";

describe("Team overview queries", () => {
  it("uses the native permission-filtered endpoints with bounded pages and matching filters", () => {
    for (const key of ["assigned", "reviews"] as const) {
      const query = new URLSearchParams(WORKSPACE_QUERIES[key].split("?")[1]);
      expect(query.get("scope")).toBe(WORKSPACE_TASK_FILTERS[key].scope);
      expect(query.get("status")).toBe(WORKSPACE_TASK_FILTERS[key].status);
      expect(query.get("take")).toBe("3");
    }
    expect(WORKSPACE_QUERIES.discussions).toContain("status=open&take=3");
    expect(WORKSPACE_QUERIES.inbox).toContain("inbox?take=3");
  });

  it("never presents an incomplete page as a total", () => {
    expect(workspaceCount({ items: [], hasMore: false })).toBe("0");
    expect(workspaceCount({ items: [1, 2], hasMore: false })).toBe("2");
    expect(workspaceCount({ items: [1, 2, 3], hasMore: true })).toBe("3+");
    expect(inboxWorkspacePage({ items: [], next: "cursor" }).hasMore).toBe(true);
    expect(inboxWorkspacePage({ items: [], next: null }).hasMore).toBe(false);
  });
});
