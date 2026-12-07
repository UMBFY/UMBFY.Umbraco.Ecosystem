import type { MediaSortDirection, MediaSortField } from "./media-sort.model.js";

export const DEFAULT_SORT_OPTIONS = [
  { field: "name", label: "Name", defaultDirection: "asc", requiresIndex: false },
  { field: "createDate", label: "Upload Date", defaultDirection: "desc", requiresIndex: false },
  { field: "updateDate", label: "Last Modified", defaultDirection: "desc", requiresIndex: false },
  { field: "umbracoBytes", label: "File Size", defaultDirection: "desc", requiresIndex: false },
  { field: "umbracoWidth", label: "Image Width", defaultDirection: "desc", requiresIndex: true },
  { field: "umbracoHeight", label: "Image Height", defaultDirection: "desc", requiresIndex: true },
  { field: "resolution", label: "Image Resolution", defaultDirection: "desc", requiresIndex: true },
  { field: "umbracoExtension", label: "File Extension", defaultDirection: "asc", requiresIndex: true },
  { field: "mediaType", label: "Media Type", defaultDirection: "asc", requiresIndex: true },
  { field: "manual", label: "Manual Order", defaultDirection: "asc", requiresIndex: true },
] as const satisfies ReadonlyArray<{
  field: MediaSortField;
  label: string;
  defaultDirection: MediaSortDirection;
  requiresIndex: boolean;
}>;

export const DEFAULT_SORT_FIELD: MediaSortField = "createDate";
export const DEFAULT_SORT_DIRECTION: MediaSortDirection = "desc";

export function getDefaultDirectionForField(field: MediaSortField): MediaSortDirection {
  return DEFAULT_SORT_OPTIONS.find((option) => option.field === field)?.defaultDirection ?? "asc";
}

export function getSortOptionLabel(field: MediaSortField): string {
  return DEFAULT_SORT_OPTIONS.find((option) => option.field === field)?.label ?? field;
}
