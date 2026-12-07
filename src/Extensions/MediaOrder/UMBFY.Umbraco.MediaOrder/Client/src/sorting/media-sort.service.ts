import {
  UMB_MEDIA_COLLECTION_CONTEXT,
  type UmbMediaCollectionFilterModel,
} from "@umbraco-cms/backoffice/media";
import {
  isMediaSortField,
  type MediaOrderConfiguration,
  type MediaSortDirection,
  type MediaSortField,
  type MediaSortState,
} from "./media-sort.model.js";
import { getDefaultDirectionForField, DEFAULT_SORT_DIRECTION, DEFAULT_SORT_FIELD } from "./media-sort.defaults.js";
import {
  canSortByField,
  createDefaultCapabilities,
  disableExtendedSortTemporarily,
  resolveSafeSortState,
  type MediaSortCapabilities,
} from "./media-sort.capabilities.js";
import {
  clearStoredPreferences,
  readStoredPreferences,
  writeStoredPreferences,
} from "../storage/preferences.js";

export type MediaCollectionContext = typeof UMB_MEDIA_COLLECTION_CONTEXT.TYPE;

/** Fields treated as already-applied product sorts during initial toolbar sync. */
const MANAGED_INITIAL_SORT_FIELDS = new Set(["name", "createDate", "umbracoBytes"]);

export function extractConfiguredAliases(
  filter?: Partial<UmbMediaCollectionFilterModel>,
  userDefinedProperties?: ReadonlyArray<{ alias: string }>,
): string[] {
  const fromFilter =
    filter?.userDefinedProperties?.map((property) => property.alias).filter(Boolean) ?? [];
  const fromContext = userDefinedProperties?.map((property) => property.alias).filter(Boolean) ?? [];
  return [...new Set([...fromFilter, ...fromContext])];
}

export function resolveInitialSortState(
  configuration: MediaOrderConfiguration,
  capabilities: MediaSortCapabilities,
  currentFilter?: Partial<UmbMediaCollectionFilterModel>,
): MediaSortState & { usedFallback: boolean; shouldApply: boolean } {
  const stored = readStoredPreferences(configuration.rememberUserChoice);
  if (stored) {
    const safe = resolveSafeSortState(
      stored.field,
      stored.direction,
      capabilities,
      configuration.defaultSortField,
      configuration.defaultSortDirection,
    );

    if (safe.usedFallback) {
      clearStoredPreferences();
    }

    return {
      field: safe.field,
      direction: safe.direction,
      usedFallback: safe.usedFallback,
      shouldApply: true,
    };
  }

  // Keep an already-applied product sort. Native Media often starts with updateDate
  // before our toolbar initializes — treat that as unmanaged so newest-first default wins.
  if (
    currentFilter?.orderBy &&
    MANAGED_INITIAL_SORT_FIELDS.has(currentFilter.orderBy) &&
    isMediaSortField(currentFilter.orderBy) &&
    canSortByField(currentFilter.orderBy, capabilities)
  ) {
    return {
      field: currentFilter.orderBy,
      direction: currentFilter.orderDirection === "asc" ? "asc" : "desc",
      usedFallback: false,
      shouldApply: false,
    };
  }

  if (currentFilter?.orderBy && !canSortByField(currentFilter.orderBy, capabilities)) {
    clearStoredPreferences();
  }

  const safeDefault = resolveSafeSortState(
    configuration.defaultSortField,
    configuration.defaultSortDirection,
    capabilities,
    configuration.defaultSortField,
    configuration.defaultSortDirection,
  );

  return {
    field: safeDefault.field,
    direction: safeDefault.direction,
    usedFallback: safeDefault.usedFallback,
    shouldApply: canSortByField(safeDefault.field, capabilities),
  };
}

export function buildSortFilter(state: MediaSortState): Partial<UmbMediaCollectionFilterModel> {
  return {
    orderBy: state.field,
    orderDirection: state.direction,
    skip: 0,
  };
}

export function applyCollectionSort(
  context: MediaCollectionContext,
  state: MediaSortState,
  capabilities: MediaSortCapabilities,
): boolean {
  if (!canSortByField(state.field, capabilities)) {
    console.warn(
      `[UMBFY.MediaOrder] Refusing unsupported orderBy '${state.field}' to avoid OrderByNotPartOfCollectionConfiguration.`,
    );
    return false;
  }

  context.pagination.setCurrentPageNumber(1);
  context.setFilter(buildSortFilter(state));
  return true;
}

export function recoverFromInvalidOrderBy(
  context: MediaCollectionContext,
  capabilities: MediaSortCapabilities,
  _configuration: MediaOrderConfiguration,
): MediaSortState {
  clearStoredPreferences();
  // Avoid re-applying createDate/umbracoBytes if the decorator path failed.
  disableExtendedSortTemporarily();
  const safeCapabilities = createDefaultCapabilities(capabilities.configuredAliases, []);
  const state: MediaSortState = { field: "name", direction: "asc" };
  applyCollectionSort(context, state, safeCapabilities);
  return state;
}

export function persistSortState(
  configuration: MediaOrderConfiguration,
  state: MediaSortState,
  capabilities: MediaSortCapabilities,
): void {
  if (!canSortByField(state.field, capabilities)) {
    clearStoredPreferences();
    return;
  }

  writeStoredPreferences(configuration.rememberUserChoice, state);
}

export function toggleSortDirection(direction: MediaSortDirection): MediaSortDirection {
  return direction === "asc" ? "desc" : "asc";
}

export function createNewestFirstSortState(): MediaSortState {
  return {
    field: DEFAULT_SORT_FIELD,
    direction: DEFAULT_SORT_DIRECTION,
  };
}

export function createSortState(
  field: MediaSortField,
  direction?: MediaSortDirection,
): MediaSortState {
  return {
    field,
    direction: direction ?? getDefaultDirectionForField(field),
  };
}

export function isManagedSortApplied(
  filter: Partial<UmbMediaCollectionFilterModel> | undefined,
  capabilities: MediaSortCapabilities,
): boolean {
  return Boolean(
    filter?.orderBy &&
      MANAGED_INITIAL_SORT_FIELDS.has(filter.orderBy) &&
      isMediaSortField(filter.orderBy) &&
      canSortByField(filter.orderBy, capabilities),
  );
}

export { canSortByField, createDefaultCapabilities };
export type { MediaSortCapabilities };
export { UMB_MEDIA_COLLECTION_CONTEXT };
