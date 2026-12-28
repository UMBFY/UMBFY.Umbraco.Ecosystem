import { describe, expect, it } from "vitest";
import {
  chipLabels,
  clear,
  createEmptyMediaFilter,
  isEmpty,
  toQueryRequest,
  type MediaFilterState,
} from "./media-filter.model.js";

describe("media-filter.model", () => {
  it("creates an empty filter and reports isEmpty", () => {
    const empty = createEmptyMediaFilter();
    expect(isEmpty(empty)).toBe(true);
    expect(chipLabels(empty)).toEqual([]);
    expect(toQueryRequest(empty)).toEqual({});
  });

  it("maps filter fields to a query request", () => {
    const filter: MediaFilterState = {
      extension: "jpg, png",
      mediaType: "Image",
      minFileSizeBytes: 1024,
      maxFileSizeBytes: 4096,
      aspectRatio: "landscape",
      favoritesOnly: true,
      missingMetadataOnly: true,
      exactDuplicatesOnly: false,
      animatedOnly: true,
    };

    expect(toQueryRequest(filter)).toEqual({
      extensions: ["jpg", "png"],
      mediaTypeAliases: ["Image"],
      minFileSizeBytes: 1024,
      maxFileSizeBytes: 4096,
      aspectRatio: 1,
      favoritesOnly: true,
      missingMetadataOnly: true,
      animatedOnly: true,
    });
  });

  it("maps aspect ratio select values to enum numbers", () => {
    expect(toQueryRequest({ ...createEmptyMediaFilter(), aspectRatio: "portrait" }).aspectRatio).toBe(
      2,
    );
    expect(toQueryRequest({ ...createEmptyMediaFilter(), aspectRatio: "square" }).aspectRatio).toBe(
      3,
    );
    expect(
      toQueryRequest({ ...createEmptyMediaFilter(), aspectRatio: "any" }).aspectRatio,
    ).toBeUndefined();
  });

  it("builds chip labels for active filters", () => {
    const filter: MediaFilterState = {
      ...createEmptyMediaFilter(),
      extension: "webp",
      favoritesOnly: true,
      exactDuplicatesOnly: true,
      aspectRatio: "square",
    };

    expect(chipLabels(filter)).toEqual([
      "Ext: webp",
      "Aspect: Square",
      "Favorites only",
      "Exact duplicates",
    ]);
    expect(isEmpty(filter)).toBe(false);
  });

  it("clear returns a fresh empty filter", () => {
    const filter: MediaFilterState = {
      ...createEmptyMediaFilter(),
      mediaType: "File",
      animatedOnly: true,
    };

    const cleared = clear(filter);
    expect(isEmpty(cleared)).toBe(true);
    expect(cleared).not.toBe(filter);
    expect(filter.mediaType).toBe("File");
  });
});
