import { afterEach, describe, expect, it } from "vitest";
import "./list-pager.element.js";
import type { UmbfyEmListPagerChange } from "./list-pager.element.js";

type Pager = HTMLElement & {
  skip: number;
  take: number;
  total: number;
  itemsOnPage?: number;
  disabled: boolean;
  hidePageSize: boolean;
  updateComplete: Promise<unknown>;
};

const mounted: HTMLElement[] = [];

/**
 * No localization is registered under test, so `localize.term` would return the
 * bare key and swallow the numbers. Substitute a formatter that keeps the key and
 * appends its arguments, so assertions can check both.
 */
async function mount(props: Partial<Pager>): Promise<Pager> {
  const el = document.createElement("umbfy-em-list-pager") as Pager;
  Object.assign(el, props);
  const localize = (el as unknown as { localize: { term: (key: string, ...args: unknown[]) => string } }).localize;
  localize.term = (key: string, ...args: unknown[]) => (args.length ? `${key}(${args.join(",")})` : key);
  document.body.appendChild(el);
  mounted.push(el);
  await el.updateComplete;
  return el;
}

function changes(el: Pager): UmbfyEmListPagerChange[] {
  const seen: UmbfyEmListPagerChange[] = [];
  el.addEventListener("umbfy-page-change", (e) => seen.push((e as CustomEvent<UmbfyEmListPagerChange>).detail));
  return seen;
}

afterEach(() => {
  for (const el of mounted.splice(0)) {
    el.remove();
  }
});

describe("umbfy-em-list-pager", () => {
  it("renders page numbers and the item range for a paged list", async () => {
    const el = await mount({ skip: 0, take: 25, total: 312, itemsOnPage: 25 });

    const pagination = el.shadowRoot?.querySelector("uui-pagination") as (Element & { total?: number; current?: number }) | null;
    expect(pagination).toBeTruthy();
    // uui-pagination counts PAGES, not items.
    expect(pagination?.total).toBe(13);
    expect(pagination?.current).toBe(1);
    expect(el.shadowRoot?.querySelector(".range")?.textContent).toContain("environmentManager_paging_range(1,25,312)");
  });

  it("renders nothing at all for an empty list", async () => {
    const el = await mount({ skip: 0, take: 100, total: 0, itemsOnPage: 0 });
    expect(el.shadowRoot?.querySelector(".pager")).toBeNull();
  });

  it("renders nothing when a single short page has nothing to offer", async () => {
    const el = await mount({ skip: 0, take: 25, total: 8, itemsOnPage: 8 });
    expect(el.shadowRoot?.querySelector(".pager")).toBeNull();
  });

  it("still offers a page size when one page holds more than the smallest size", async () => {
    const el = await mount({ skip: 0, take: 50, total: 40, itemsOnPage: 40 });
    expect(el.shadowRoot?.querySelector(".pager")).toBeTruthy();
    expect(el.shadowRoot?.querySelector("uui-pagination")).toBeNull();
    expect(el.shadowRoot?.querySelector(".page-size select")).toBeTruthy();
  });

  it("hides the page size when the caller fixes it", async () => {
    const el = await mount({ skip: 0, take: 25, total: 312, hidePageSize: true });
    expect(el.shadowRoot?.querySelector(".page-size")).toBeNull();
  });

  it("emits the skip for the page that was clicked", async () => {
    const el = await mount({ skip: 0, take: 25, total: 312, itemsOnPage: 25 });
    const seen = changes(el);

    const pagination = el.shadowRoot?.querySelector("uui-pagination") as Element & { current: number };
    pagination.current = 4;
    pagination.dispatchEvent(new Event("change"));

    expect(seen).toEqual([{ skip: 75, take: 25 }]);
  });

  it("does not emit when the clicked page is the one already shown", async () => {
    const el = await mount({ skip: 50, take: 25, total: 312, itemsOnPage: 25 });
    const seen = changes(el);

    const pagination = el.shadowRoot?.querySelector("uui-pagination") as Element & { current: number };
    pagination.current = 3;
    pagination.dispatchEvent(new Event("change"));

    expect(seen).toEqual([]);
  });

  it("ignores paging while a request is in flight", async () => {
    const el = await mount({ skip: 0, take: 25, total: 312, itemsOnPage: 25, disabled: true });
    const seen = changes(el);

    const pagination = el.shadowRoot?.querySelector("uui-pagination") as Element & { current: number };
    pagination.current = 5;
    pagination.dispatchEvent(new Event("change"));

    expect(seen).toEqual([]);
  });

  it("returns to the first page when the page size changes", async () => {
    const el = await mount({ skip: 200, take: 25, total: 312, itemsOnPage: 25 });
    const seen = changes(el);

    const select = el.shadowRoot?.querySelector(".page-size select") as HTMLSelectElement;
    select.value = "100";
    select.dispatchEvent(new Event("change"));

    expect(seen).toEqual([{ skip: 0, take: 100 }]);
  });

  it("offers every shared page size, with the active one selected", async () => {
    const el = await mount({ skip: 0, take: 50, total: 312, itemsOnPage: 50 });

    const options = [...(el.shadowRoot?.querySelectorAll(".page-size option") ?? [])] as HTMLOptionElement[];
    expect(options.map((o) => o.value)).toEqual(["25", "50", "100"]);
    expect(options.find((o) => o.selected)?.value).toBe("50");
  });

  it("shows the real range of a short final page", async () => {
    const el = await mount({ skip: 300, take: 25, total: 312, itemsOnPage: 12 });
    const range = el.shadowRoot?.querySelector(".range")?.textContent ?? "";
    expect(range).toContain("environmentManager_paging_range(301,312,312)");
  });

  it("exposes the pager as a labelled navigation region", async () => {
    const el = await mount({ skip: 0, take: 25, total: 312, itemsOnPage: 25 });
    const nav = el.shadowRoot?.querySelector("nav");
    expect(nav).toBeTruthy();
    expect(nav?.getAttribute("aria-label")).toBeTruthy();
    expect(el.shadowRoot?.querySelector('[aria-live="polite"]')).toBeTruthy();
  });
});
