export interface EditorialTask {
  title: string;
  priority: "low" | "normal" | "high";
  dueDate?: string | null;
  assigneeName: string;
  isAssignee: boolean;
  isCreator: boolean;
  canEdit: boolean;
  status: string;
  availableActions: string[];
}

export function localDate(now = new Date()): string {
  return [now.getFullYear(), String(now.getMonth() + 1).padStart(2, "0"), String(now.getDate()).padStart(2, "0")].join("-");
}
export const taskStatus = (status: string): string => ({
  open: "To do", "in-progress": "In progress", "awaiting-review": "In review",
  resolved: "Completed", cancelled: "Cancelled",
})[status] ?? status;

export const taskPriority = (priority: string): string => ({
  low: "Low", normal: "Normal", high: "High",
})[priority] ?? priority;

export const UPCOMING_DEADLINE_DAYS = 3;
export type TaskDeadline = {
  kind: "overdue" | "today" | "soon";
  label: string;
  color: "danger" | "warning";
};

// Compare date-only calendar values in UTC to avoid DST and local-midnight offsets.
function calendarDay(value: string): number | undefined {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return undefined;
  const timestamp = Date.parse(value + "T00:00:00Z");
  if (!Number.isFinite(timestamp) || new Date(timestamp).toISOString().slice(0, 10) !== value) return undefined;
  return timestamp / 86_400_000;
}

export function taskDeadline(task?: EditorialTask | null, today = localDate()): TaskDeadline | undefined {
  if (!task?.dueDate || !["open", "in-progress", "awaiting-review"].includes(task.status)) return undefined;
  const dueDay = calendarDay(task.dueDate);
  const currentDay = calendarDay(today);
  if (dueDay === undefined || currentDay === undefined) return undefined;
  const days = dueDay - currentDay;
  if (days < 0) return { kind: "overdue", label: "Overdue", color: "danger" };
  if (days === 0) return { kind: "today", label: "Due today", color: "warning" };
  if (days <= UPCOMING_DEADLINE_DAYS)
    return { kind: "soon", label: days === 1 ? "Due tomorrow" : "Due in " + days + " days", color: "warning" };
  return undefined;
}

export function isOverdue(task: EditorialTask, today = localDate()): boolean {
  return taskDeadline(task, today)?.kind === "overdue";
}
