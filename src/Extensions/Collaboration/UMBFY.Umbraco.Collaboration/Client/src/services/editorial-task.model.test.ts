import { describe, it, expect } from "vitest";
import { isOverdue, localDate, taskStatus, taskDeadline, type EditorialTask } from "./editorial-task.model.js";
const task: EditorialTask = { title: "Update page", priority: "high", dueDate: "2026-12-26", assigneeName: "Editor",
  isAssignee: true, isCreator: false, canEdit: false, status: "open", availableActions: ["in-progress"] };
describe("editorial tasks", () => {
  it("compares calendar dates in local time and excludes closed tasks", () => {
    expect(localDate(new Date(2026, 11, 26, 23, 55))).toBe("2026-12-26");
    expect(isOverdue(task, "2026-12-26")).toBe(false);
    expect(isOverdue(task, "2026-12-27")).toBe(true);
    expect(isOverdue({ ...task, status: "resolved" }, "2026-12-27")).toBe(false);
    expect(isOverdue({ ...task, status: "cancelled" }, "2026-12-27")).toBe(false);
  });
  it.each([
    ["2026-12-25", "overdue", "Overdue"],
    ["2026-12-27", "today", "Due today"],
    ["2026-12-28", "soon", "Due tomorrow"],
    ["2026-12-29", "soon", "Due in 2 days"],
    ["2026-12-30", "soon", "Due in 3 days"],
    ["2026-12-31", undefined, undefined],
  ])("classifies calendar deadline %s", (dueDate, kind, label) => {
    const deadline = taskDeadline({ ...task, dueDate }, "2026-12-27");
    expect(deadline?.kind).toBe(kind);
    expect(deadline?.label).toBe(label);
  });
  it("does not highlight absent, invalid or inactive deadlines", () => {
    for (const dueDate of [null, undefined, "2026-02-30", "not a date"]) {
      expect(taskDeadline({ ...task, dueDate }, "2026-12-27")).toBeUndefined();
    }
    for (const status of ["resolved", "cancelled", "removed"]) {
      expect(taskDeadline({ ...task, status }, "2026-12-27")).toBeUndefined();
    }
    expect(taskDeadline(undefined)).toBeUndefined();
  });
  it("handles calendar month/year boundaries and short DST days", () => {
    expect(taskDeadline({ ...task, dueDate: "2027-01-01" }, "2026-12-30")?.label).toBe("Due in 2 days");
    expect(taskDeadline({ ...task, dueDate: "2027-03-29" }, "2027-03-27")?.label).toBe("Due in 2 days");
  });
  it("maps discussion states to task labels", () => {
    expect(taskStatus("awaiting-review")).toBe("In review");
    expect(taskStatus("resolved")).toBe("Completed");
  });
});
