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

export function isOverdue(task: EditorialTask, today = localDate()): boolean {
  return Boolean(task.dueDate && task.dueDate < today && !["resolved", "cancelled"].includes(task.status));
}
