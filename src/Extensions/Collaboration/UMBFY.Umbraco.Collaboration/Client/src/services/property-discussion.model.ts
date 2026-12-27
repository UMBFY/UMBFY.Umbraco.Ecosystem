import type { ResourceKind } from "./discussions-api.js";
import { encodeFolderName } from "@umbraco-cms/backoffice/router";

export interface FieldContext {
  resourceKind: ResourceKind;
  resourceKey: string;
  resourceName: string;
  alias: string;
  culture: string | null;
}
export interface PropertyTarget {
  propertyKey: string;
  propertyName: string;
  culture: string | null;
  propertyAlias?: string | null;
  navigationCulture?: string | null;
  tabName?: string | null;
  orphaned: boolean;
}
export interface PropertyDiscussionView {
  target: PropertyTarget;
  requestType: "note" | "change-request";
  assigneeName?: string | null;
  isAssignee: boolean;
  status: string;
  availableActions: string[];
}

export const statusLabel = (status: string): string => ({
  open: "Open", "in-progress": "In progress", "awaiting-review": "Awaiting review",
  resolved: "Resolved", removed: "Removed", cancelled: "Cancelled",
})[status] ?? "Open";

export const actionLabel = (status: string): string => ({
  open: "Reopen", "in-progress": "Mark in progress", "awaiting-review": "Submit for review",
  resolved: "Resolve", cancelled: "Cancel task",
})[status] ?? "Update";

export const requestTypeLabel = (type: string): string => type === "change-request" ? "Change request" : "Note";

export function fieldQuery(field: FieldContext): URLSearchParams {
  const query = new URLSearchParams({ propertyAlias: field.alias });
  if (field.culture) query.set("culture", field.culture);
  return query;
}

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export function fieldLink(kind: ResourceKind, key: string, target: PropertyTarget): string | undefined {
  if (!GUID.test(key) || target.orphaned || !target.propertyAlias) return undefined;
  const content = kind === "content";
  const variant = content ? encodeURIComponent(target.navigationCulture ?? target.culture ?? "invariant") : "invariant";
  const base = content
    ? "/umbraco/section/content/workspace/document/edit/" + key + "/" + variant + "/view/content"
    : "/umbraco/section/media/workspace/media/edit/" + key + "/invariant/view/media";
  const tab = target.tabName ? "/tab/" + encodeFolderName(target.tabName) : "";
  const hash = new URLSearchParams({ collaborationField: target.propertyAlias, resource: key,
    culture: target.culture ?? "" });
  return base + tab + "#" + hash.toString();
}
