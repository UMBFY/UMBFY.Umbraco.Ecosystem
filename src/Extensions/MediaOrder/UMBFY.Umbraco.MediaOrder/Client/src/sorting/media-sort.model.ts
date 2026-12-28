export const MEDIA_SORT_FIELDS = [
  "name",
  "createDate",
  "updateDate",
  "umbracoBytes",
  "umbracoWidth",
  "umbracoHeight",
  "resolution",
  "umbracoExtension",
  "mediaType",
  "manual",
] as const;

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
  requiresIndex?: boolean;
}

export interface MediaOrderFeatureFlags {
  folderPreferences: boolean;
  advancedFilters: boolean;
  favorites: boolean;
  smartCollections: boolean;
  duplicateDetection: boolean;
  metadataIndexing: boolean;
  insights: boolean;
  contentGuardIntegration: boolean;
}

export interface MediaOrderLimits {
  maxPageSize: number;
  maxBatchSize: number;
  largeFileThresholdBytes: number;
}

export interface MediaOrderConfiguration {
  defaultSortField: MediaSortField;
  defaultSortDirection: MediaSortDirection;
  rememberUserChoice: boolean;
  sortOptions: MediaSortOption[];
  features: MediaOrderFeatureFlags;
  limits: MediaOrderLimits;
}

export function isMediaSortField(value: string): value is MediaSortField {
  return (MEDIA_SORT_FIELDS as readonly string[]).includes(value);
}

export function isMediaSortDirection(value: string): value is MediaSortDirection {
  return value === "asc" || value === "desc";
}
