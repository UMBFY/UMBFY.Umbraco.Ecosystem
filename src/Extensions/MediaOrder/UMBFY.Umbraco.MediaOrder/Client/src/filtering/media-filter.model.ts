import type { MediaQueryRequestDto } from "../api/media-order-api.js";

/** UI aspect-ratio filter; maps to MediaAspectRatioFilter enum (1/2/3) in the query API. */
export type MediaAspectRatio = "any" | "landscape" | "portrait" | "square";

export interface MediaFilterState {
  extension: string;
  mediaType: string;
  minFileSizeBytes: number | null;
  maxFileSizeBytes: number | null;
  aspectRatio: MediaAspectRatio;
  favoritesOnly: boolean;
  missingMetadataOnly: boolean;
  exactDuplicatesOnly: boolean;
  animatedOnly: boolean;
}

const ASPECT_RATIO_QUERY: Record<Exclude<MediaAspectRatio, "any">, number> = {
  landscape: 1,
  portrait: 2,
  square: 3,
};

export function createEmptyMediaFilter(): MediaFilterState {
  return {
    extension: "",
    mediaType: "",
    minFileSizeBytes: null,
    maxFileSizeBytes: null,
    aspectRatio: "any",
    favoritesOnly: false,
    missingMetadataOnly: false,
    exactDuplicatesOnly: false,
    animatedOnly: false,
  };
}

export function clearMediaFilter(_filter?: MediaFilterState): MediaFilterState {
  return createEmptyMediaFilter();
}

function splitCsv(value: string): string[] {
  return value
    .split(/[,;\s]+/)
    .map((part) => part.trim())
    .filter(Boolean);
}

export function isMediaFilterEmpty(filter: MediaFilterState): boolean {
  return (
    !filter.extension.trim() &&
    !filter.mediaType.trim() &&
    filter.minFileSizeBytes == null &&
    filter.maxFileSizeBytes == null &&
    filter.aspectRatio === "any" &&
    !filter.favoritesOnly &&
    !filter.missingMetadataOnly &&
    !filter.exactDuplicatesOnly &&
    !filter.animatedOnly
  );
}

export function mediaFilterToQueryRequest(filter: MediaFilterState): MediaQueryRequestDto {
  const extensions = splitCsv(filter.extension);
  const mediaTypeAliases = splitCsv(filter.mediaType);
  const request: MediaQueryRequestDto = {};

  if (extensions.length) {
    request.extensions = extensions;
  }
  if (mediaTypeAliases.length) {
    request.mediaTypeAliases = mediaTypeAliases;
  }
  if (filter.minFileSizeBytes != null && Number.isFinite(filter.minFileSizeBytes)) {
    request.minFileSizeBytes = filter.minFileSizeBytes;
  }
  if (filter.maxFileSizeBytes != null && Number.isFinite(filter.maxFileSizeBytes)) {
    request.maxFileSizeBytes = filter.maxFileSizeBytes;
  }
  if (filter.aspectRatio !== "any") {
    request.aspectRatio = ASPECT_RATIO_QUERY[filter.aspectRatio];
  }
  if (filter.favoritesOnly) {
    request.favoritesOnly = true;
  }
  if (filter.missingMetadataOnly) {
    request.missingMetadataOnly = true;
  }
  if (filter.exactDuplicatesOnly) {
    request.exactDuplicatesOnly = true;
  }
  if (filter.animatedOnly) {
    request.animatedOnly = true;
  }

  return request;
}

/** Alias matching the requested helper name. */
export const toQueryRequest = mediaFilterToQueryRequest;

export function mediaFilterChipLabels(filter: MediaFilterState): string[] {
  const chips: string[] = [];

  if (filter.extension.trim()) {
    chips.push(`Ext: ${filter.extension.trim()}`);
  }
  if (filter.mediaType.trim()) {
    chips.push(`Type: ${filter.mediaType.trim()}`);
  }
  if (filter.minFileSizeBytes != null) {
    chips.push(`Min size: ${filter.minFileSizeBytes}`);
  }
  if (filter.maxFileSizeBytes != null) {
    chips.push(`Max size: ${filter.maxFileSizeBytes}`);
  }
  if (filter.aspectRatio !== "any") {
    chips.push(
      `Aspect: ${filter.aspectRatio.charAt(0).toUpperCase()}${filter.aspectRatio.slice(1)}`,
    );
  }
  if (filter.favoritesOnly) {
    chips.push("Favorites only");
  }
  if (filter.missingMetadataOnly) {
    chips.push("Missing metadata");
  }
  if (filter.exactDuplicatesOnly) {
    chips.push("Exact duplicates");
  }
  if (filter.animatedOnly) {
    chips.push("Animated only");
  }

  return chips;
}

/** Alias matching the requested helper name. */
export const chipLabels = mediaFilterChipLabels;

/** Alias matching the requested helper name. */
export const isEmpty = isMediaFilterEmpty;

/** Alias matching the requested helper name. */
export const clear = clearMediaFilter;
