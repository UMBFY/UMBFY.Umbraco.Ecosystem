import { css, html, nothing, customElement, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import {
  UMBFY_PAGE_SIZES,
  normalisePageSize,
  readPaginationEventPage,
  resolvePaging,
  skipForPage,
  type UmbfyPageSize,
} from "@umbfy/umbraco-shared-backoffice";

/** `skip` to load next, and the page size in force. */
export interface UmbfyEmListPagerChange {
  readonly skip: number;
  readonly take: UmbfyPageSize;
}

/**
 * Footer for every Environment Manager list: item range, page numbers and a per-page
 * size. The page arithmetic comes from the shared UMBFY paging model so the
 * deployment, approval and recovery lists cannot drift apart or disagree on an edge.
 *
 * The element is intentionally local to this package: a custom element bundled
 * into two independently versioned RCLs would collide on `customElements.define`
 * in one backoffice. Only the arithmetic is shared.
 *
 * Emits `umbfy-page-change` with {@link UmbfyEmListPagerChange} detail. A pager
 * that fits on one page and offers no larger size renders nothing.
 */
@customElement("umbfy-em-list-pager")
export class UmbfyEmListPagerElement extends UmbLitElement {
  /** Zero-based offset of the page currently rendered. */
  @property({ type: Number })
  skip = 0;

  /** Page size currently in force. */
  @property({ type: Number })
  take: number = UMBFY_PAGE_SIZES[0];

  /** Items matching the query across every page. */
  @property({ type: Number })
  total = 0;

  /** Items rendered on this page; lets a short final page report a true range. */
  @property({ type: Number, attribute: "items-on-page" })
  itemsOnPage?: number;

  /** Disables every control while a request is in flight. */
  @property({ type: Boolean, reflect: true })
  disabled = false;

  /** Hides the per-page control for lists whose size is fixed by the caller. */
  @property({ type: Boolean, attribute: "hide-page-size" })
  hidePageSize = false;

  @state()
  private _announcement = "";

  override render() {
    const paging = resolvePaging({
      skip: this.skip,
      take: this.take,
      total: this.total,
      itemsOnPage: this.itemsOnPage,
    });

    // A single page of the smallest size has nothing to offer: no pages to walk
    // and no larger size to pick.
    if (!paging.isPaged && (this.hidePageSize || paging.total <= UMBFY_PAGE_SIZES[0])) {
      return nothing;
    }

    return html`
      <nav class="pager" aria-label=${this.localize.term("environmentManager_paging_label")}>
        <span class="range">
          ${this.localize.term(
            "environmentManager_paging_range",
            paging.range.from,
            paging.range.to,
            paging.range.total,
          )}
        </span>

        ${paging.isPaged
          ? html`<uui-pagination
              .total=${paging.pages}
              .current=${paging.page}
              ?disabled=${this.disabled}
              @change=${this.#onPageChange}
            ></uui-pagination>`
          : nothing}

        ${this.hidePageSize
          ? nothing
          : html`<label class="page-size">
              <span>${this.localize.term("environmentManager_paging_perPage")}</span>
              <select
                ?disabled=${this.disabled}
                aria-label=${this.localize.term("environmentManager_paging_perPage")}
                @change=${this.#onPageSizeChange}
              >
                ${UMBFY_PAGE_SIZES.map(
                  (size) => html`<option value=${size} ?selected=${size === paging.take}>${size}</option>`,
                )}
              </select>
            </label>`}

        <span class="sr-only" role="status" aria-live="polite">${this._announcement}</span>
      </nav>
    `;
  }

  #onPageChange(event: Event) {
    const page = readPaginationEventPage(event);
    if (page === undefined || this.disabled) {
      return;
    }

    const take = normalisePageSize(this.take);
    const skip = skipForPage(page, take);
    if (skip === this.skip) {
      return;
    }

    this.#announce(page);
    this.#emit({ skip, take });
  }

  #onPageSizeChange(event: Event) {
    if (this.disabled) {
      return;
    }

    const take = normalisePageSize((event.target as HTMLSelectElement).value);
    if (take === normalisePageSize(this.take)) {
      return;
    }

    // A size change always returns to the first page: keeping the offset would
    // land the editor somewhere unrelated in the list.
    this.#emit({ skip: 0, take });
  }

  #announce(page: number) {
    const pages = resolvePaging({ skip: this.skip, take: this.take, total: this.total }).pages;
    this._announcement = this.localize.term("environmentManager_paging_pageAnnouncement", page, pages);
  }

  #emit(detail: UmbfyEmListPagerChange) {
    this.dispatchEvent(
      new CustomEvent<UmbfyEmListPagerChange>("umbfy-page-change", {
        detail,
        bubbles: true,
        composed: true,
      }),
    );
  }

  static override styles = css`
    :host {
      display: block;
    }

    .pager {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: var(--uui-size-space-4);
      padding-top: var(--uui-size-space-4);
      border-top: 1px solid var(--uui-color-divider);
    }

    .range {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      font-variant-numeric: tabular-nums;
      flex: 1 1 auto;
      min-width: 0;
    }

    uui-pagination {
      flex: 0 0 auto;
    }

    .page-size {
      display: inline-flex;
      align-items: center;
      gap: var(--uui-size-space-2);
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      flex: 0 0 auto;
    }

    .page-size select {
      font: inherit;
      color: var(--uui-color-text);
      background: var(--uui-color-surface);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      padding: var(--uui-size-space-1) var(--uui-size-space-2);
    }

    .page-size select:disabled {
      opacity: 0.6;
      cursor: not-allowed;
    }

    .sr-only {
      position: absolute;
      width: 1px;
      height: 1px;
      padding: 0;
      margin: -1px;
      overflow: hidden;
      clip: rect(0, 0, 0, 0);
      white-space: nowrap;
      border: 0;
    }
  `;
}

export default UmbfyEmListPagerElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-em-list-pager": UmbfyEmListPagerElement;
  }
}
