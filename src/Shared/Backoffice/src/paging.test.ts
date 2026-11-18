import { describe, expect, it } from "vitest";
import {
  UMBFY_DEFAULT_PAGE_SIZE,
  UMBFY_PAGE_SIZES,
  clampPage,
  hasNextPage,
  hasPreviousPage,
  normalisePageSize,
  pageCount,
  pageForSkip,
  pageRange,
  readPaginationEventPage,
  resolvePaging,
  skipForPage,
} from "./paging.js";

describe("normalisePageSize", () => {
  it("accepts every offered size", () => {
    for (const size of UMBFY_PAGE_SIZES) {
      expect(normalisePageSize(size)).toBe(size);
    }
  });

  it("accepts a numeric string, as persisted settings return", () => {
    expect(normalisePageSize("50")).toBe(50);
  });

  it("falls back for values that are not offered", () => {
    expect(normalisePageSize(17)).toBe(UMBFY_DEFAULT_PAGE_SIZE);
    expect(normalisePageSize("abc")).toBe(UMBFY_DEFAULT_PAGE_SIZE);
    expect(normalisePageSize(undefined)).toBe(UMBFY_DEFAULT_PAGE_SIZE);
    expect(normalisePageSize(null)).toBe(UMBFY_DEFAULT_PAGE_SIZE);
    expect(normalisePageSize(-25)).toBe(UMBFY_DEFAULT_PAGE_SIZE);
  });

  it("honours an explicit fallback", () => {
    expect(normalisePageSize("nope", 100)).toBe(100);
  });
});

describe("pageCount", () => {
  it("never reports zero pages, so a pager cannot read 'page 1 of 0'", () => {
    expect(pageCount(0, 25)).toBe(1);
  });

  it("counts a partial final page", () => {
    expect(pageCount(26, 25)).toBe(2);
    expect(pageCount(50, 25)).toBe(2);
    expect(pageCount(51, 25)).toBe(3);
  });

  it("survives a hostile page size", () => {
    expect(pageCount(100, 0)).toBe(pageCount(100, UMBFY_DEFAULT_PAGE_SIZE));
    expect(pageCount(100, -5)).toBe(pageCount(100, UMBFY_DEFAULT_PAGE_SIZE));
    expect(pageCount(100, Number.NaN)).toBe(pageCount(100, UMBFY_DEFAULT_PAGE_SIZE));
  });

  it("treats a negative total as empty", () => {
    expect(pageCount(-10, 25)).toBe(1);
  });
});

describe("clampPage", () => {
  it("keeps a page inside the available range", () => {
    expect(clampPage(9, 30, 25)).toBe(2);
    expect(clampPage(1, 30, 25)).toBe(1);
  });

  it("floors below one", () => {
    expect(clampPage(0, 100, 25)).toBe(1);
    expect(clampPage(-3, 100, 25)).toBe(1);
  });

  it("clamps to page 1 when the list is empty", () => {
    expect(clampPage(4, 0, 25)).toBe(1);
  });
});

describe("skipForPage / pageForSkip", () => {
  it("round-trips", () => {
    for (const page of [1, 2, 3, 17]) {
      expect(pageForSkip(skipForPage(page, 25), 25)).toBe(page);
    }
  });

  it("page 1 starts at zero", () => {
    expect(skipForPage(1, 25)).toBe(0);
  });

  it("never returns a negative skip", () => {
    expect(skipForPage(0, 25)).toBe(0);
    expect(skipForPage(-5, 25)).toBe(0);
  });

  it("maps a skip inside a page to that page", () => {
    expect(pageForSkip(24, 25)).toBe(1);
    expect(pageForSkip(25, 25)).toBe(2);
  });
});

describe("pageRange", () => {
  it("describes a full first page", () => {
    expect(pageRange(0, 25, 312)).toEqual({ from: 1, to: 25, total: 312 });
  });

  it("describes a short final page from the real item count", () => {
    expect(pageRange(300, 12, 312)).toEqual({ from: 301, to: 312, total: 312 });
  });

  it("collapses to zero for an empty list", () => {
    expect(pageRange(0, 0, 0)).toEqual({ from: 0, to: 0, total: 0 });
  });

  it("reports zero when the page is empty although the total is not", () => {
    expect(pageRange(100, 0, 10)).toEqual({ from: 0, to: 0, total: 10 });
  });

  it("never runs past the total when the server over-reports a page", () => {
    expect(pageRange(0, 999, 10)).toEqual({ from: 1, to: 10, total: 10 });
  });
});

describe("hasPreviousPage / hasNextPage", () => {
  it("has no previous on the first page", () => {
    expect(hasPreviousPage(0)).toBe(false);
    expect(hasPreviousPage(25)).toBe(true);
  });

  it("has a next page only while items remain", () => {
    expect(hasNextPage(0, 25, 26)).toBe(true);
    expect(hasNextPage(25, 25, 26)).toBe(false);
    expect(hasNextPage(0, 25, 25)).toBe(false);
    expect(hasNextPage(0, 25, 0)).toBe(false);
  });
});

describe("resolvePaging", () => {
  it("derives a first page", () => {
    const paging = resolvePaging({ skip: 0, take: 25, total: 312, itemsOnPage: 25 });
    expect(paging).toMatchObject({
      page: 1,
      pages: 13,
      skip: 0,
      take: 25,
      total: 312,
      hasPrevious: false,
      hasNext: true,
      isPaged: true,
    });
    expect(paging.range).toEqual({ from: 1, to: 25, total: 312 });
  });

  it("hides the footer when everything fits on one page", () => {
    expect(resolvePaging({ skip: 0, take: 25, total: 25, itemsOnPage: 25 }).isPaged).toBe(false);
  });

  it("clamps a skip left over from a wider result set back to the last page", () => {
    // The user was on page 9, then narrowed the filter to 30 matches.
    const paging = resolvePaging({ skip: 200, take: 25, total: 30 });
    expect(paging.page).toBe(2);
    expect(paging.skip).toBe(25);
    expect(paging.range).toEqual({ from: 26, to: 30, total: 30 });
    expect(paging.hasNext).toBe(false);
    expect(paging.hasPrevious).toBe(true);
  });

  it("stays usable for an empty result", () => {
    const paging = resolvePaging({ skip: 0, take: 25, total: 0, itemsOnPage: 0 });
    expect(paging).toMatchObject({ page: 1, pages: 1, hasPrevious: false, hasNext: false, isPaged: false });
    expect(paging.range).toEqual({ from: 0, to: 0, total: 0 });
  });

  it("infers the item count of a short final page when the caller does not track it", () => {
    expect(resolvePaging({ skip: 25, take: 25, total: 30 }).range).toEqual({ from: 26, to: 30, total: 30 });
  });

  it("normalises an unsupported page size instead of dividing by it", () => {
    expect(resolvePaging({ skip: 0, take: 7, total: 100 }).take).toBe(UMBFY_DEFAULT_PAGE_SIZE);
  });
});

describe("readPaginationEventPage", () => {
  it("reads the page from the pagination element", () => {
    expect(readPaginationEventPage({ target: { current: 4 } } as unknown as Event)).toBe(4);
  });

  it("reads a numeric string", () => {
    expect(readPaginationEventPage({ target: { current: "3" } } as unknown as Event)).toBe(3);
  });

  it("ignores an event with no usable page", () => {
    expect(readPaginationEventPage({ target: null } as unknown as Event)).toBeUndefined();
    expect(readPaginationEventPage({ target: {} } as unknown as Event)).toBeUndefined();
    expect(readPaginationEventPage({ target: { current: 0 } } as unknown as Event)).toBeUndefined();
    expect(readPaginationEventPage({ target: { current: "x" } } as unknown as Event)).toBeUndefined();
  });
});
