/**
 * Paging model shared by every UMBFY backoffice list.
 *
 * Pure functions only — no strings and no DOM. Callers render Umbraco's own
 * `<uui-pagination>` (whose `total` is a PAGE count and `current` is a 1-based
 * page) and localise the range label themselves, so this module never needs a
 * translation and can be unit tested without a browser.
 *
 * Every input is treated as hostile: a server that returns `total: -1`, a
 * persisted page size of `"abc"`, or a `skip` left over from a wider page must
 * degrade to a sane page rather than render an empty list with no way back.
 */

/** Page sizes offered by the "per page" control. */
export const UMBFY_PAGE_SIZES = [25, 50, 100] as const;

export type UmbfyPageSize = (typeof UMBFY_PAGE_SIZES)[number];

/** Default page size for every UMBFY list. */
export const UMBFY_DEFAULT_PAGE_SIZE: UmbfyPageSize = 25;

function toCount(value: unknown): number {
  const numeric = typeof value === "number" ? value : Number(value);
  if (!Number.isFinite(numeric) || numeric <= 0) {
    return 0;
  }
  return Math.floor(numeric);
}

/**
 * Coerces anything (query string, `localStorage`, a stale config value) to an
 * offered page size, falling back to {@link UMBFY_DEFAULT_PAGE_SIZE}.
 */
export function normalisePageSize(value: unknown, fallback: UmbfyPageSize = UMBFY_DEFAULT_PAGE_SIZE): UmbfyPageSize {
  const numeric = typeof value === "number" ? value : Number(value);
  const match = UMBFY_PAGE_SIZES.find((size) => size === numeric);
  return match ?? fallback;
}

/** Number of pages for `total` items. Always at least 1, so a pager never reads "page 1 of 0". */
export function pageCount(total: unknown, pageSize: unknown): number {
  const size = toCount(pageSize) || UMBFY_DEFAULT_PAGE_SIZE;
  return Math.max(1, Math.ceil(toCount(total) / size));
}

/** Clamps a 1-based page into the range the current total actually has. */
export function clampPage(page: unknown, total: unknown, pageSize: unknown): number {
  const requested = Math.max(1, toCount(page) || 1);
  return Math.min(requested, pageCount(total, pageSize));
}

/** `skip` for a 1-based page. */
export function skipForPage(page: unknown, pageSize: unknown): number {
  const size = toCount(pageSize) || UMBFY_DEFAULT_PAGE_SIZE;
  return Math.max(0, (Math.max(1, toCount(page) || 1) - 1) * size);
}

/** 1-based page containing `skip`. */
export function pageForSkip(skip: unknown, pageSize: unknown): number {
  const size = toCount(pageSize) || UMBFY_DEFAULT_PAGE_SIZE;
  return Math.floor(toCount(skip) / size) + 1;
}

/** Inclusive 1-based item range displayed on the current page. */
export interface UmbfyPageRange {
  /** First item shown, 1-based. `0` when there is nothing to show. */
  readonly from: number;
  /** Last item shown, 1-based. `0` when there is nothing to show. */
  readonly to: number;
  /** Items matching the query across every page. */
  readonly total: number;
}

/**
 * Range label input: "showing {from}–{to} of {total}".
 *
 * `itemsOnPage` is the length of the array actually rendered, so a short final
 * page reports the real `to` instead of the arithmetic one.
 */
export function pageRange(skip: unknown, itemsOnPage: unknown, total: unknown): UmbfyPageRange {
  const resolvedTotal = toCount(total);
  const count = toCount(itemsOnPage);
  if (resolvedTotal === 0 || count === 0) {
    return { from: 0, to: 0, total: resolvedTotal };
  }
  const from = Math.min(toCount(skip) + 1, resolvedTotal);
  const to = Math.min(from + count - 1, resolvedTotal);
  return { from, to, total: resolvedTotal };
}

export function hasPreviousPage(skip: unknown): boolean {
  return toCount(skip) > 0;
}

export function hasNextPage(skip: unknown, pageSize: unknown, total: unknown): boolean {
  const size = toCount(pageSize) || UMBFY_DEFAULT_PAGE_SIZE;
  return toCount(skip) + size < toCount(total);
}

/** What a list component holds: the window it asked for, and what the server said the total was. */
export interface UmbfyPagingState {
  readonly skip: number;
  readonly take: number;
  readonly total: number;
  /** Items rendered on this page; defaults to a full page when the caller does not track it. */
  readonly itemsOnPage?: number;
}

/** Everything a pager footer needs, derived in one call. */
export interface UmbfyPaging {
  readonly page: number;
  readonly pages: number;
  readonly skip: number;
  readonly take: UmbfyPageSize;
  readonly total: number;
  readonly range: UmbfyPageRange;
  readonly hasPrevious: boolean;
  readonly hasNext: boolean;
  /** `false` when everything fits on one page, so the footer can hide itself. */
  readonly isPaged: boolean;
}

/**
 * Resolves a raw list response into a consistent pager state.
 *
 * A `skip` past the end (the user was on page 9 and then narrowed the filter)
 * is clamped to the last page, and `skip` reports the clamped value so the
 * caller can re-query instead of showing an empty page with a dead "previous".
 */
export function resolvePaging(state: UmbfyPagingState): UmbfyPaging {
  const take = normalisePageSize(state.take);
  const total = toCount(state.total);
  const pages = pageCount(total, take);
  const page = clampPage(pageForSkip(state.skip, take), total, take);
  const skip = skipForPage(page, take);
  const itemsOnPage = state.itemsOnPage === undefined ? Math.max(0, Math.min(take, total - skip)) : toCount(state.itemsOnPage);
  return {
    page,
    pages,
    skip,
    take,
    total,
    range: pageRange(skip, itemsOnPage, total),
    hasPrevious: hasPreviousPage(skip),
    hasNext: hasNextPage(skip, take, total),
    isPaged: pages > 1,
  };
}

/**
 * Reads the 1-based page out of a `<uui-pagination>` `change` event.
 * Returns `undefined` when the event did not carry a usable page.
 */
export function readPaginationEventPage(event: Event): number | undefined {
  const current = (event.target as { current?: unknown } | null)?.current;
  const numeric = typeof current === "number" ? current : Number(current);
  if (!Number.isFinite(numeric) || numeric < 1) {
    return undefined;
  }
  return Math.floor(numeric);
}
