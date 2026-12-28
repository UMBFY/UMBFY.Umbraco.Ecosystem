import type { Assignee } from "./assignee-picker-modal.token.js";

export const ASSIGNEE_PAGE_SIZE = 25;

export function assigneesPath(path: string, query: string, search: string, after?: string | null): string {
  const parameters = new URLSearchParams(query);
  parameters.set("take", String(ASSIGNEE_PAGE_SIZE));
  if (search.trim()) parameters.set("search", search.trim());
  if (after) parameters.set("after", after);
  return path + "/assignees?" + parameters.toString();
}

export const userGroupsLabel = (assignee: Assignee): string => assignee.userGroups.join(", ") || "No user group";

/** Users can be renamed between two pages, so the same user may be returned twice. */
export const appendAssignees = (current: Assignee[], next: Assignee[]): Assignee[] =>
  [...current, ...next.filter(item => !current.some(existing => existing.key === item.key))];
