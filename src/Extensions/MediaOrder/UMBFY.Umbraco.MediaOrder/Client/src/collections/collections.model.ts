import type { MediaQueryRequestDto } from "../api/media-order-api.js";

export type SmartCollectionId =
  | "recentlyUploaded"
  | "recentlyModified"
  | "largeFiles"
  | "favorites"
  | "exactDuplicates"
  | "missingMetadata"
  | "indexFailed";

export interface SmartCollectionDefinition {
  id: SmartCollectionId;
  label: string;
  description: string;
  icon: string;
  emptyTitle: string;
  emptyText: string;
}

export const SMART_COLLECTIONS: SmartCollectionDefinition[] = [
  {
    id: "recentlyUploaded",
    label: "Recently uploaded",
    description: "Newest files first",
    icon: "icon-cloud-upload",
    emptyTitle: "No uploads yet",
    emptyText: "Files you can access appear here as soon as they are uploaded and indexed.",
  },
  {
    id: "recentlyModified",
    label: "Recently modified",
    description: "Latest changes first",
    icon: "icon-edit",
    emptyTitle: "Nothing changed recently",
    emptyText: "Media you or your team edit will show up here.",
  },
  {
    id: "largeFiles",
    label: "Large files",
    description: "Above the size threshold",
    icon: "icon-box",
    emptyTitle: "No large files",
    emptyText: "Nothing exceeds the configured size threshold. Nice and lean.",
  },
  {
    id: "favorites",
    label: "My favorites",
    description: "Media you starred",
    icon: "icon-star",
    emptyTitle: "No favorites yet",
    emptyText: "Star media from Browse or from this view to keep it one click away.",
  },
  {
    id: "exactDuplicates",
    label: "Exact duplicates",
    description: "Identical file content",
    icon: "icon-documents",
    emptyTitle: "No duplicates found",
    emptyText: "No two files have identical content. Duplicates appear after files are fingerprinted.",
  },
  {
    id: "missingMetadata",
    label: "Missing metadata",
    description: "Size, type or dimensions unknown",
    icon: "icon-alert",
    emptyTitle: "Metadata looks complete",
    emptyText: "Every indexed file has its size, type and (for images) dimensions.",
  },
  {
    id: "indexFailed",
    label: "Needs attention",
    description: "Files that could not be read",
    icon: "icon-wrong",
    emptyTitle: "No problems found",
    emptyText: "All files were read successfully by the index.",
  },
];

export type CollectionSource =
  | { kind: "smart"; id: SmartCollectionId }
  | { kind: "saved"; searchKey: string; name: string; definition: Record<string, unknown> }
  | { kind: "adhoc"; label: string; definition: Record<string, unknown> };

export const PAGE_SIZES = [25, 50, 100] as const;

/** Request keys a saved or handed-over definition may set; anything else (paging, sort injection) is dropped. */
const DEFINITION_KEYS = new Set<keyof MediaQueryRequestDto>([
  "folderKey",
  "includeDescendants",
  "search",
  "sortField",
  "sortDirection",
  "mediaTypeAliases",
  "extensions",
  "mimeTypes",
  "minFileSizeBytes",
  "maxFileSizeBytes",
  "createdAfterUtc",
  "createdBeforeUtc",
  "updatedAfterUtc",
  "updatedBeforeUtc",
  "minWidth",
  "maxWidth",
  "minHeight",
  "maxHeight",
  "aspectRatio",
  "animatedOnly",
  "missingMetadataOnly",
  "exactDuplicatesOnly",
  "potentiallyUnusedOnly",
  "favoritesOnly",
  "smartCollection",
  "importOperationKey",
  "indexFailedOnly",
]);

export function sanitiseDefinition(definition: Record<string, unknown>): MediaQueryRequestDto {
  const result: Record<string, unknown> = {};
  for (const [key, value] of Object.entries(definition ?? {})) {
    if (DEFINITION_KEYS.has(key as keyof MediaQueryRequestDto) && value !== undefined && value !== "") {
      result[key] = value;
    }
  }
  return result as MediaQueryRequestDto;
}

export interface CollectionSortOption {
  id: string;
  label: string;
  field?: string;
  direction?: "asc" | "desc";
}

/** "default" keeps the collection's own order (newest first, largest first, …). */
export const SORT_OPTIONS: CollectionSortOption[] = [
  { id: "default", label: "Collection default" },
  { id: "newest", label: "Newest upload", field: "createDate", direction: "desc" },
  { id: "oldest", label: "Oldest upload", field: "createDate", direction: "asc" },
  { id: "modified", label: "Recently modified", field: "updateDate", direction: "desc" },
  { id: "name", label: "Name A–Z", field: "name", direction: "asc" },
  { id: "largest", label: "Largest first", field: "umbracoBytes", direction: "desc" },
  { id: "smallest", label: "Smallest first", field: "umbracoBytes", direction: "asc" },
];

export interface CollectionRefinements {
  sortId?: string;
  mediaTypeAlias?: string | null;
}

export function buildCollectionQuery(
  source: CollectionSource,
  page: number,
  pageSize: number,
  search: string,
  refinements: CollectionRefinements = {},
): MediaQueryRequestDto {
  const base: MediaQueryRequestDto =
    source.kind === "smart" ? { smartCollection: source.id } : sanitiseDefinition(source.definition);
  const trimmed = search.trim();
  const sort = SORT_OPTIONS.find((o) => o.id === refinements.sortId && o.field);
  return {
    ...base,
    ...(trimmed ? { search: trimmed } : {}),
    ...(sort ? { sortField: sort.field, sortDirection: sort.direction } : {}),
    ...(refinements.mediaTypeAlias ? { mediaTypeAliases: [refinements.mediaTypeAlias] } : {}),
    skip: Math.max(0, page - 1) * pageSize,
    take: pageSize,
  };
}

export function pageCount(total: number, pageSize: number): number {
  return Math.max(1, Math.ceil(Math.max(0, total) / Math.max(1, pageSize)));
}

export function describeRange(page: number, pageSize: number, total: number): string {
  if (total <= 0) {
    return "0 items";
  }
  const from = (page - 1) * pageSize + 1;
  const to = Math.min(total, page * pageSize);
  return `${from.toLocaleString()}–${to.toLocaleString()} of ${total.toLocaleString()}`;
}

export function sourceTitle(source: CollectionSource): string {
  if (source.kind === "smart") {
    return SMART_COLLECTIONS.find((c) => c.id === source.id)?.label ?? "Collection";
  }
  return source.kind === "saved" ? source.name : source.label;
}
