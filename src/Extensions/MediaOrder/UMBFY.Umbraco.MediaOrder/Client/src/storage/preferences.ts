import type { MediaSortDirection, MediaSortField } from "../sorting/media-sort.model.js";

export const PREFERENCE_FIELD_KEY = "umbfy.mediaOrder.field";
export const PREFERENCE_DIRECTION_KEY = "umbfy.mediaOrder.direction";

export interface StoredMediaSortPreferences {
  field: MediaSortField;
  direction: MediaSortDirection;
}

export function readStoredPreferences(
  rememberUserChoice: boolean,
): StoredMediaSortPreferences | undefined {
  if (!rememberUserChoice || typeof localStorage === "undefined") {
    return undefined;
  }

  const field = localStorage.getItem(PREFERENCE_FIELD_KEY);
  const direction = localStorage.getItem(PREFERENCE_DIRECTION_KEY);

  if (!field || !direction) {
    return undefined;
  }

  return normalizeStoredPreferences(field, direction);
}

export function writeStoredPreferences(
  rememberUserChoice: boolean,
  preferences: StoredMediaSortPreferences,
): void {
  if (!rememberUserChoice || typeof localStorage === "undefined") {
    return;
  }

  localStorage.setItem(PREFERENCE_FIELD_KEY, preferences.field);
  localStorage.setItem(PREFERENCE_DIRECTION_KEY, preferences.direction);
}

export function clearStoredPreferences(): void {
  if (typeof localStorage === "undefined") {
    return;
  }

  localStorage.removeItem(PREFERENCE_FIELD_KEY);
  localStorage.removeItem(PREFERENCE_DIRECTION_KEY);
}

export function normalizeStoredPreferences(
  field: string,
  direction: string,
): StoredMediaSortPreferences | undefined {
  if (!isAllowedField(field) || !isAllowedDirection(direction)) {
    return undefined;
  }

  return { field, direction };
}

function isAllowedField(value: string): value is MediaSortField {
  return value === "name" || value === "createDate" || value === "umbracoBytes";
}

function isAllowedDirection(value: string): value is MediaSortDirection {
  return value === "asc" || value === "desc";
}
