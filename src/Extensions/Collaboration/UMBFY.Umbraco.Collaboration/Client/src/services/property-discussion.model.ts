import type { ResourceKind } from "./discussions-api.js";
import { encodeFolderName } from "@umbraco-cms/backoffice/router";

export interface FieldContext {
  resourceKind: ResourceKind;
  resourceKey: string;
  resourceName: string;
  alias: string;
  culture: string | null;
  blockKey?: string;
}
export interface PropertyTarget {
  propertyKey: string;
  propertyName: string;
  culture: string | null;
  propertyAlias?: string | null;
  navigationCulture?: string | null;
  tabName?: string | null;
  orphaned: boolean;
  blockKey?: string | null;
  blockTypeKey?: string | null;
  blockName?: string | null;
  canSelectBlocks?: boolean;
}
export interface DiscussionBlock {
  key: string;
  typeKey: string;
  name: string;
}

export function discussionTargetLabel(target: PropertyTarget): string {
  return target.blockKey ? target.propertyName + " / " + (target.blockName || "Block") : target.propertyName;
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
  if (field.blockKey) query.set("blockKey", field.blockKey);
  return query;
}

/** Scope describes the persisted anchor, never the language of the currently open workspace. */
export function discussionScopeLabel(target?: PropertyTarget | null, resourceCulture?: string | null): string {
  if (!target) return resourceCulture ? "Language: " + resourceCulture : "Entire item";
  if (target.blockKey) return target.culture ? "Block · Language: " + target.culture : "Shared block";
  return target.culture ? "Language: " + target.culture : "Shared field";
}

/** A variant field must open its own culture; navigationCulture is for invariant fields only. */
export function discussionWorkspaceVariant(kind: ResourceKind, target?: PropertyTarget | null, resourceCulture?: string | null): string {
  if (kind === "media") return "invariant";
  return encodeURIComponent(target ? target.culture ?? target.navigationCulture ?? "invariant" : resourceCulture ?? "invariant");
}

/** Used by the native field focus extension to avoid focusing another variant or segment. */
export function matchesFieldAnchor(hash: URLSearchParams, resource: string, alias: string,
  culture: string | null | undefined, segment: string | null | undefined): boolean {
  return !segment && hash.get("resource")?.toLowerCase() === resource.toLowerCase() &&
    hash.get("collaborationField") === alias && hash.has("culture") &&
    (culture ?? "").toLowerCase() === hash.get("culture")!.toLowerCase();
}

const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export function blockFromFieldAnchor(hash: URLSearchParams, resource: string, alias: string, culture: string | null | undefined,
  segment: string | null | undefined): string | undefined {
  const block = hash.get("collaborationBlock");
  return block && GUID.test(block) && matchesFieldAnchor(hash, resource, alias, culture, segment) ? block : undefined;
}

export function fieldLink(kind: ResourceKind, key: string, target: PropertyTarget): string | undefined {
  if (!GUID.test(key) || target.orphaned || !target.propertyAlias) return undefined;
  const content = kind === "content";
  const variant = discussionWorkspaceVariant(kind, target);
  const base = content
    ? "/umbraco/section/content/workspace/document/edit/" + key + "/" + variant + "/view/content"
    : "/umbraco/section/media/workspace/media/edit/" + key + "/invariant/view/media";
  const tab = target.tabName ? "/tab/" + encodeFolderName(target.tabName) : "";
  const hash = new URLSearchParams({ collaborationField: target.propertyAlias, resource: key,
    culture: target.culture ?? "" });
  if (target.blockKey && GUID.test(target.blockKey)) hash.set("collaborationBlock", target.blockKey);
  return base + tab + "#" + hash.toString();
}
