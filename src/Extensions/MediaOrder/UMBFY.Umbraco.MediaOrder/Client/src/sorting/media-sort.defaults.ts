import type { MediaSortDirection, MediaSortField } from "./media-sort.model.js";

export const DEFAULT_SORT_OPTIONS = [
  { field: "name", label: "Name", defaultDirection: "asc" },
  { field: "createDate", label: "Upload Date", defaultDirection: "desc" },
  { field: "umbracoBytes", label: "File Size", defaultDirection: "desc" },
] as const satisfies ReadonlyArray<{
  field: MediaSortField;
  label: string;
  defaultDirection: MediaSortDirection;
}>;

export const DEFAULT_SORT_FIELD: MediaSortField = "createDate";
export const DEFAULT_SORT_DIRECTION: MediaSortDirection = "desc";

export function getDefaultDirectionForField(field: MediaSortField): MediaSortDirection {
  return DEFAULT_SORT_OPTIONS.find((option) => option.field === field)?.defaultDirection ?? "asc";
}

export function getSortOptionLabel(field: MediaSortField): string {
  return DEFAULT_SORT_OPTIONS.find((option) => option.field === field)?.label ?? field;
}
