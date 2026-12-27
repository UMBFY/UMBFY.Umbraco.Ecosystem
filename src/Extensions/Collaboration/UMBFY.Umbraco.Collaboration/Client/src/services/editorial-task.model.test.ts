import { describe, it, expect } from "vitest";
import { isOverdue, localDate, taskStatus, type EditorialTask } from "./editorial-task.model.js";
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
  it("maps discussion states to task labels", () => {
    expect(taskStatus("awaiting-review")).toBe("In review");
    expect(taskStatus("resolved")).toBe("Completed");
  });
});
