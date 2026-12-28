import { fetchConfiguration, type AuthConfig } from "../api/media-order-api.js";
import type { MediaOrderConfiguration, MediaSortField } from "../sorting/media-sort.model.js";
import { isMediaSortDirection, isMediaSortField } from "../sorting/media-sort.model.js";
import {
  DEFAULT_SORT_DIRECTION,
  DEFAULT_SORT_FIELD,
  DEFAULT_SORT_OPTIONS,
} from "../sorting/media-sort.defaults.js";

const DEFAULT_FEATURES = {
  folderPreferences: true,
  advancedFilters: true,
  favorites: true,
  smartCollections: true,
  duplicateDetection: true,
  metadataIndexing: true,
  insights: true,
  contentGuardIntegration: true,
} as const;

const DEFAULT_LIMITS = {
  maxPageSize: 100,
  maxBatchSize: 100,
  largeFileThresholdBytes: 10 * 1024 * 1024,
} as const;

export function createMediaOrderConfiguration(): MediaOrderConfiguration {
  return {
    defaultSortField: DEFAULT_SORT_FIELD,
    defaultSortDirection: DEFAULT_SORT_DIRECTION,
    rememberUserChoice: true,
    sortOptions: DEFAULT_SORT_OPTIONS.map((option) => ({ ...option })),
    features: { ...DEFAULT_FEATURES },
    limits: { ...DEFAULT_LIMITS },
  };
}

export async function loadMediaOrderConfiguration(
  getAuthConfig?: () => Promise<AuthConfig>,
): Promise<MediaOrderConfiguration> {
  if (!getAuthConfig) {
    return createMediaOrderConfiguration();
  }

  try {
    const dto = await fetchConfiguration(getAuthConfig);
    const defaultSortField = isMediaSortField(dto.defaultSortField)
      ? dto.defaultSortField
      : DEFAULT_SORT_FIELD;
    const defaultSortDirection = isMediaSortDirection(dto.defaultSortDirection)
      ? dto.defaultSortDirection
      : DEFAULT_SORT_DIRECTION;

    const sortOptions = (dto.sortOptions?.length ? dto.sortOptions : DEFAULT_SORT_OPTIONS)
      .filter((option) => isMediaSortField(option.field))
      .map((option) => ({
        field: option.field as MediaSortField,
        label: option.label,
        defaultDirection: isMediaSortDirection(option.defaultDirection)
          ? option.defaultDirection
          : ("asc" as const),
        requiresIndex: Boolean(option.requiresIndex),
      }));

    return {
      defaultSortField,
      defaultSortDirection,
      rememberUserChoice: dto.rememberUserChoice,
      sortOptions: sortOptions.length
        ? sortOptions
        : DEFAULT_SORT_OPTIONS.map((option) => ({ ...option })),
      features: {
        folderPreferences: dto.features?.folderPreferences ?? true,
        advancedFilters: dto.features?.advancedFilters ?? true,
        favorites: dto.features?.favorites ?? true,
        smartCollections: dto.features?.smartCollections ?? true,
        duplicateDetection: dto.features?.duplicateDetection ?? true,
        metadataIndexing: dto.features?.metadataIndexing ?? true,
        insights: dto.features?.insights ?? true,
        contentGuardIntegration: dto.features?.contentGuardIntegration ?? true,
      },
      limits: {
        maxPageSize: dto.limits?.maxPageSize ?? DEFAULT_LIMITS.maxPageSize,
        maxBatchSize: dto.limits?.maxBatchSize ?? DEFAULT_LIMITS.maxBatchSize,
        largeFileThresholdBytes:
          dto.limits?.largeFileThresholdBytes ?? DEFAULT_LIMITS.largeFileThresholdBytes,
      },
    };
  } catch {
    return createMediaOrderConfiguration();
  }
}
