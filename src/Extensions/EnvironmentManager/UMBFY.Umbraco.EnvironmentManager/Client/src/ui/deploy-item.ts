import type { ComparisonDifferenceDto } from "../api/comparisons.api.js";
import type { DeployContentDto } from "../api/deploy.api.js";

/** The entity types "Push to" and "Pull from" are offered on. */
export const DEPLOY_ENTITY_TYPES = ["document", "document-root", "media", "media-root", "document-type"] as const;

/** What someone picked in a tree. */
export type DeployItem = {
  direction: "push" | "pull";
  entityType: (typeof DEPLOY_ENTITY_TYPES)[number];
  /** Missing for the root of a tree. */
  key?: string | null;
  name: string;
};

const ROOT_KEY = "00000000-0000-0000-0000-000000000000";

export const isContent = (item: DeployItem): boolean => item.entityType !== "document-type";

export const isRoot = (item: DeployItem): boolean => item.entityType.endsWith("-root");

/** Whether a difference in the schema is about this item. */
export const isFor = (difference: ComparisonDifferenceDto, item: DeployItem): boolean =>
  !!item.key && difference.stableKey.toLowerCase().endsWith(`:${item.key.toLowerCase()}`);

/** Undefined for an item of the schema. */
export function toContent(item: DeployItem, descendants: boolean, linkedMedia: boolean): DeployContentDto | undefined {
  if (!isContent(item)) return undefined;
  const keys = [isRoot(item) || !item.key ? ROOT_KEY : item.key];
  const documents = item.entityType.startsWith("document");
  return {
    documents: documents ? keys : [],
    media: documents ? [] : keys,
    descendants: descendants || isRoot(item),
    linkedMedia: documents && linkedMedia,
  };
}

/** As the server has it: administrators do not need the permission. */
export function canDeploy(user?: { isAdmin?: boolean; fallbackPermissions?: string[] }): boolean {
  return !!user && (user.isAdmin === true || (user.fallbackPermissions ?? []).includes("UMBFY.EnvironmentManager.ExecutePromotion"));
}
