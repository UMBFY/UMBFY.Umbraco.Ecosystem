import { describe, expect, it, vi } from "vitest";
import { createMediaOrderConfiguration } from "../compatibility/configuration.js";
import {
  applyCollectionSort,
  createSortState,
  resolveInitialSortState,
  toggleSortDirection,
} from "./media-sort.service.js";

describe("media sort service", () => {
  it("resolves server defaults when no preference exists", () => {
    const configuration = createMediaOrderConfiguration();
    expect(resolveInitialSortState(configuration)).toEqual({
      field: "createDate",
      direction: "desc",
    });
  });

  it("resets pagination when applying sort", () => {
    const setFilter = vi.fn();
    const setCurrentPageNumber = vi.fn();
    const context = {
      pagination: { setCurrentPageNumber },
      setFilter,
    };

    applyCollectionSort(context as never, createSortState("umbracoBytes", "asc"));

    expect(setCurrentPageNumber).toHaveBeenCalledWith(1);
    expect(setFilter).toHaveBeenCalledWith({
      orderBy: "umbracoBytes",
      orderDirection: "asc",
      skip: 0,
    });
  });

  it("toggles direction", () => {
    expect(toggleSortDirection("asc")).toBe("desc");
    expect(toggleSortDirection("desc")).toBe("asc");
  });
});
