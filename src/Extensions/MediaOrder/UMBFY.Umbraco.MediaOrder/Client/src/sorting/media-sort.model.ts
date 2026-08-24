export const MEDIA_SORT_FIELDS = ["name", "createDate", "umbracoBytes"] as const;

export type MediaSortField = (typeof MEDIA_SORT_FIELDS)[number];

export type MediaSortDirection = "asc" | "desc";

export interface MediaSortState {
  field: MediaSortField;
  direction: MediaSortDirection;
}

export interface MediaSortOption {
  field: MediaSortField;
  label: string;
  defaultDirection: MediaSortDirection;
}

export interface MediaOrderConfiguration {
  defaultSortField: MediaSortField;
  defaultSortDirection: MediaSortDirection;
  rememberUserChoice: boolean;
  sortOptions: MediaSortOption[];
}

export function isMediaSortField(value: string): value is MediaSortField {
  return (MEDIA_SORT_FIELDS as readonly string[]).includes(value);
}

export function isMediaSortDirection(value: string): value is MediaSortDirection {
  return value === "asc" || value === "desc";
}
