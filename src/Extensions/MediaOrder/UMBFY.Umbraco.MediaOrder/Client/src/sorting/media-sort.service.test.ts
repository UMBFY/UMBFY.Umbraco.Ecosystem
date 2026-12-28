import { beforeEach, describe, expect, it, vi } from "vitest";
import {
  canSortByField,
  createDefaultCapabilities,
  EXTENDED_SORT_DISABLED_SESSION_KEY,
  resolveSafeSortState,
} from "./media-sort.capabilities.js";
import {
  applyCollectionSort,
  buildSortFilter,
  createSortState,
  recoverFromInvalidOrderBy,
  resolveInitialSortState,
} from "./media-sort.service.js";
import { createMediaOrderConfiguration } from "../compatibility/configuration.js";
import {
  PREFERENCE_DIRECTION_KEY,
  PREFERENCE_FIELD_KEY,
  clearStoredPreferences,
} from "../storage/preferences.js";

describe("media sort capabilities", () => {
  beforeEach(() => {
    sessionStorage.removeItem(EXTENDED_SORT_DISABLED_SESSION_KEY);
  });

  it("always allows name", () => {
    expect(canSortByField("name", createDefaultCapabilities())).toBe(true);
  });

  it("allows configured properties", () => {
    const capabilities = createDefaultCapabilities(["creator", "updateDate"]);
    expect(canSortByField("creator", capabilities)).toBe(true);
    expect(canSortByField("updateDate", capabilities)).toBe(true);
  });

  it("rejects unconfigured non-package properties before API request", () => {
    const capabilities = createDefaultCapabilities([]);
    expect(canSortByField("someCustomAlias", capabilities)).toBe(false);
  });

  it("allows package-extended createDate and umbracoBytes", () => {
    const capabilities = createDefaultCapabilities([]);
    expect(canSortByField("createDate", capabilities)).toBe(true);
    expect(canSortByField("umbracoBytes", capabilities)).toBe(true);
  });

  it("falls back safely for invalid persisted createDate when extended fields disabled", () => {
    const capabilities = {
      configuredAliases: [],
      packageExtendedFields: [] as const,
      metadataIndexingEnabled: false,
    };
    expect(resolveSafeSortState("createDate", "desc", capabilities)).toEqual({
      field: "name",
      direction: "asc",
      usedFallback: true,
    });
  });

  it("falls back safely for invalid persisted umbracoBytes when extended fields disabled", () => {
    const capabilities = {
      configuredAliases: [],
      packageExtendedFields: [] as const,
      metadataIndexingEnabled: false,
    };
    expect(resolveSafeSortState("umbracoBytes", "desc", capabilities).field).toBe("name");
  });

  it("allows index-backed fields when metadata indexing is enabled", () => {
    expect(canSortByField("umbracoWidth", createDefaultCapabilities([], undefined, true))).toBe(true);
    expect(canSortByField("umbracoWidth", createDefaultCapabilities([], undefined, false))).toBe(false);
  });
});

describe("media sort service", () => {
  beforeEach(() => {
    clearStoredPreferences();
    sessionStorage.removeItem(EXTENDED_SORT_DISABLED_SESSION_KEY);
  });

  it("maps fields and resets skip", () => {
    expect(buildSortFilter(createSortState("name", "asc"))).toEqual({
      orderBy: "name",
      orderDirection: "asc",
      skip: 0,
    });
  });

  it("does not apply unsupported filters", () => {
    const setFilter = vi.fn();
    const context = {
      pagination: { setCurrentPageNumber: vi.fn() },
      setFilter,
    };

    const applied = applyCollectionSort(
      context as never,
      createSortState("name"),
      { configuredAliases: [], packageExtendedFields: [] },
    );

    expect(applied).toBe(true);
    expect(setFilter).toHaveBeenCalled();
  });

  it("refuses unsupported orderBy before calling setFilter", () => {
    const setFilter = vi.fn();
    const context = {
      pagination: { setCurrentPageNumber: vi.fn() },
      setFilter,
    };

    const applied = applyCollectionSort(
      context as never,
      { field: "createDate", direction: "desc" },
      { configuredAliases: [], packageExtendedFields: [] },
    );

    expect(applied).toBe(false);
    expect(setFilter).not.toHaveBeenCalled();
  });

  it("clears invalid stored preferences and falls back", () => {
    localStorage.setItem(PREFERENCE_FIELD_KEY, "createDate");
    localStorage.setItem(PREFERENCE_DIRECTION_KEY, "desc");

    const result = resolveInitialSortState(
      createMediaOrderConfiguration(),
      { configuredAliases: [], packageExtendedFields: [] },
    );

    expect(result.field).toBe("name");
    expect(result.usedFallback).toBe(true);
    expect(localStorage.getItem(PREFERENCE_FIELD_KEY)).toBeNull();
  });

  it("recovers to name and disables extended sorts after invalid orderBy", () => {
    const setFilter = vi.fn();
    const context = {
      pagination: { setCurrentPageNumber: vi.fn() },
      setFilter,
    };

    const recovered = recoverFromInvalidOrderBy(
      context as never,
      createDefaultCapabilities(),
      createMediaOrderConfiguration(),
    );

    expect(recovered).toEqual({ field: "name", direction: "asc" });
    expect(setFilter).toHaveBeenCalledWith({
      orderBy: "name",
      orderDirection: "asc",
      skip: 0,
    });
    expect(sessionStorage.getItem(EXTENDED_SORT_DISABLED_SESSION_KEY)).toBe("1");
    expect(canSortByField("createDate", createDefaultCapabilities())).toBe(false);
  });

  it("applies package default createDate desc when extended sorting is available", () => {
    const result = resolveInitialSortState(
      createMediaOrderConfiguration(),
      createDefaultCapabilities(),
    );

    expect(result).toMatchObject({
      field: "createDate",
      direction: "desc",
      shouldApply: true,
    });
  });

  it("does not keep native updateDate as the Media listing sort", () => {
    const result = resolveInitialSortState(
      createMediaOrderConfiguration(),
      createDefaultCapabilities(["updateDate", "creator"]),
      { orderBy: "updateDate", orderDirection: "desc" },
    );

    expect(result).toMatchObject({
      field: "createDate",
      direction: "desc",
      shouldApply: true,
    });
  });

  it("keeps an already applied product sort", () => {
    const result = resolveInitialSortState(
      createMediaOrderConfiguration(),
      createDefaultCapabilities(),
      { orderBy: "name", orderDirection: "asc" },
    );

    expect(result).toMatchObject({
      field: "name",
      direction: "asc",
      shouldApply: false,
    });
  });
});
