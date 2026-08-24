import { UMB_COLLECTION_CONTEXT } from "@umbraco-cms/backoffice/collection";
import type { UmbDefaultCollectionContext } from "@umbraco-cms/backoffice/collection";
import type { UmbMediaCollectionFilterModel } from "@umbraco-cms/backoffice/media";
import type { MediaOrderConfiguration, MediaSortDirection, MediaSortField, MediaSortState } from "./media-sort.model.js";
import { getDefaultDirectionForField } from "./media-sort.defaults.js";
import { readStoredPreferences, writeStoredPreferences } from "../storage/preferences.js";

type MediaCollectionContext = UmbDefaultCollectionContext<
  { unique: string; entityType: string },
  UmbMediaCollectionFilterModel
>;

export function resolveInitialSortState(
  configuration: MediaOrderConfiguration,
  currentFilter?: Partial<UmbMediaCollectionFilterModel>,
): MediaSortState {
  const stored = readStoredPreferences(configuration.rememberUserChoice);
  if (stored) {
    return stored;
  }

  if (currentFilter?.orderBy && isSortField(currentFilter.orderBy)) {
    return {
      field: currentFilter.orderBy,
      direction: currentFilter.orderDirection === "asc" ? "asc" : "desc",
    };
  }

  return {
    field: configuration.defaultSortField,
    direction: configuration.defaultSortDirection,
  };
}

export function applyCollectionSort(
  context: MediaCollectionContext,
  state: MediaSortState,
): void {
  context.pagination.setCurrentPageNumber(1);
  context.setFilter({
    orderBy: state.field,
    orderDirection: state.direction,
    skip: 0,
  });
}

export function persistSortState(
  configuration: MediaOrderConfiguration,
  state: MediaSortState,
): void {
  writeStoredPreferences(configuration.rememberUserChoice, state);
}

export function toggleSortDirection(direction: MediaSortDirection): MediaSortDirection {
  return direction === "asc" ? "desc" : "asc";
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

export function isManagedSortApplied(filter?: Partial<UmbMediaCollectionFilterModel>): boolean {
  return Boolean(filter?.orderBy && isSortField(filter.orderBy));
}

export const MEDIA_COLLECTION_CONTEXT = UMB_COLLECTION_CONTEXT;

function isSortField(value: string): value is MediaSortField {
  return value === "name" || value === "createDate" || value === "umbracoBytes";
}
