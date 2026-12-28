import type { MediaSortDirection, MediaSortField } from "./media-sort.model.js";
import { DEFAULT_SORT_DIRECTION, DEFAULT_SORT_FIELD } from "./media-sort.defaults.js";

/** Fields this package can sort via its IMediaListViewService decorator without the metadata index. */
export const PACKAGE_EXTENDED_SORT_FIELDS = [
  "createDate",
  "updateDate",
  "umbracoBytes",
] as const satisfies readonly MediaSortField[];

/** Fields that require the package metadata index for correct ordering. */
export const INDEX_BACKED_SORT_FIELDS = [
  "umbracoWidth",
  "umbracoHeight",
  "resolution",
  "umbracoExtension",
  "mediaType",
  "manual",
] as const satisfies readonly MediaSortField[];

/** Session flag set after OrderByNotPartOfCollectionConfiguration so reload cannot re-break Media. */
export const EXTENDED_SORT_DISABLED_SESSION_KEY = "umbfy.mediaOrder.extendedSortDisabled";

export interface MediaSortCapabilities {
  /** Aliases present in the active Media list-view includeProperties / userDefinedProperties. */
  configuredAliases: readonly string[];
  /** Package-backed fields that bypass IncludeProperties validation. */
  packageExtendedFields: readonly MediaSortField[];
  /** Whether metadata indexing is enabled (allows index-backed sort fields). */
  metadataIndexingEnabled: boolean;
}

export function isExtendedSortTemporarilyDisabled(): boolean {
  if (typeof sessionStorage === "undefined") {
    return false;
  }

  return sessionStorage.getItem(EXTENDED_SORT_DISABLED_SESSION_KEY) === "1";
}

export function disableExtendedSortTemporarily(): void {
  if (typeof sessionStorage === "undefined") {
    return;
  }

  sessionStorage.setItem(EXTENDED_SORT_DISABLED_SESSION_KEY, "1");
}

export function enableExtendedSortTemporarily(): void {
  if (typeof sessionStorage === "undefined") {
    return;
  }

  sessionStorage.removeItem(EXTENDED_SORT_DISABLED_SESSION_KEY);
}

export function createDefaultCapabilities(
  configuredAliases: readonly string[] = [],
  packageExtendedFields: readonly MediaSortField[] = PACKAGE_EXTENDED_SORT_FIELDS,
  metadataIndexingEnabled = true,
): MediaSortCapabilities {
  return {
    configuredAliases,
    packageExtendedFields: isExtendedSortTemporarilyDisabled() ? [] : packageExtendedFields,
    metadataIndexingEnabled,
  };
}

/**
 * name is always natively sortable.
 * Package-extended fields are allowed when the MediaOrder backend decorator is installed.
 * Index-backed fields require metadata indexing.
 * Any other field requires presence in the active collection configuration.
 */
export function canSortByField(field: string, capabilities: MediaSortCapabilities): boolean {
  if (field === "name") {
    return true;
  }

  if ((PACKAGE_EXTENDED_SORT_FIELDS as readonly string[]).includes(field)) {
    return capabilities.packageExtendedFields.includes(field as MediaSortField);
  }

  if ((INDEX_BACKED_SORT_FIELDS as readonly string[]).includes(field)) {
    return capabilities.metadataIndexingEnabled;
  }

  return capabilities.configuredAliases.some(
    (alias) => alias.toLowerCase() === field.toLowerCase(),
  );
}

export function resolveSafeSortState(
  field: string | undefined,
  direction: string | undefined,
  capabilities: MediaSortCapabilities,
  fallbackField: MediaSortField = DEFAULT_SORT_FIELD,
  fallbackDirection: MediaSortDirection = DEFAULT_SORT_DIRECTION,
): { field: MediaSortField; direction: MediaSortDirection; usedFallback: boolean } {
  const normalizedDirection: MediaSortDirection =
    direction === "asc" || direction === "desc" ? direction : fallbackDirection;

  if (field && canSortByField(field, capabilities)) {
    return {
      field: field as MediaSortField,
      direction: normalizedDirection,
      usedFallback: !(direction === "asc" || direction === "desc"),
    };
  }

  if (canSortByField(fallbackField, capabilities)) {
    return {
      field: fallbackField,
      direction: fallbackDirection,
      usedFallback: true,
    };
  }

  return {
    field: "name",
    direction: "asc",
    usedFallback: true,
  };
}
