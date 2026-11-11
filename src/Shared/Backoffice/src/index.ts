export function requireNonEmptyString(value: string | null | undefined, name: string): string {
  if (typeof value !== "string" || value.trim().length === 0) {
    throw new Error(`${name} must be a non-empty string.`);
  }

  return value;
}

export function umbracoAppPluginsPath(packageFolder: string): string {
  const folder = requireNonEmptyString(packageFolder, "packageFolder");
  return `/App_Plugins/${folder}/`;
}

export {
  UMBFY_DEFAULT_PAGE_SIZE,
  UMBFY_PAGE_SIZES,
  clampPage,
  hasNextPage,
  hasPreviousPage,
  normalisePageSize,
  pageCount,
  pageForSkip,
  pageRange,
  readPaginationEventPage,
  resolvePaging,
  skipForPage,
} from "./paging.js";
export type { UmbfyPageRange, UmbfyPageSize, UmbfyPaging, UmbfyPagingState } from "./paging.js";
