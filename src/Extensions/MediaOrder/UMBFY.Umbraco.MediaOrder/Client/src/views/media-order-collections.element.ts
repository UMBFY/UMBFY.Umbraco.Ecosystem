import { css, customElement, html, nothing, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { UMB_MEDIA_TREE_PICKER_MODAL } from "@umbraco-cms/backoffice/media";
import { createAuthConfigLoader } from "../api/auth.js";
import {
  addFavorite,
  bulkAddFavorites,
  bulkMove,
  bulkRemoveFavorites,
  deleteSavedSearch,
  describeError,
  exportSelectionCsv,
  fetchIndexStatus,
  fetchMediaTypeLabels,
  listSavedSearches,
  queryMedia,
  removeFavorite,
  type MediaBulkOperationResultDto,
  type MediaIndexHealthDto,
  type MediaQueryItemDto,
  type MediaSavedSearchDto,
  type MediaTypeLabelDto,
} from "../api/media-order-api.js";
import {
  buildCollectionQuery,
  describeRange,
  pageCount,
  PAGE_SIZES,
  SMART_COLLECTIONS,
  SORT_OPTIONS,
  sourceTitle,
  type CollectionSource,
  type SmartCollectionId,
} from "../collections/collections.model.js";
import { UMBFY_BULK_RENAME_MODAL, UMBFY_FOLDER_IMPORT_MODAL, UMBFY_PREVIEW_MODAL } from "../modals/tokens.js";
import { formatMediaBytes } from "../utils/format-media-bytes.js";
import { MediaTypeLabels } from "../utils/media-type-labels.js";
import { editMediaPath, navigateTo, takePendingCollectionFilter } from "../utils/navigation.js";

type ViewMode = "grid" | "table";

const VIEW_KEY = "umbfy.mediaOrder.collections.view";
const PAGE_SIZE_KEY = "umbfy.mediaOrder.collections.pageSize";

function readSetting(key: string): string | null {
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}

function writeSetting(key: string, value: string) {
  try {
    localStorage.setItem(key, value);
  } catch {
    // Per-viewer convenience only.
  }
}

@customElement("umbfy-media-order-collections")
export class UmbfyMediaOrderCollectionsElement extends UmbLitElement {
  @state() private _source: CollectionSource = { kind: "smart", id: "recentlyUploaded" };
  @state() private _items: MediaQueryItemDto[] = [];
  @state() private _total = 0;
  @state() private _page = 1;
  @state() private _pageSize: number = Number(readSetting(PAGE_SIZE_KEY)) || 50;
  @state() private _view: ViewMode = readSetting(VIEW_KEY) === "table" ? "table" : "grid";
  @state() private _search = "";
  @state() private _loading = false;
  @state() private _error?: string;
  @state() private _saved: MediaSavedSearchDto[] = [];
  @state() private _selection = new Set<string>();
  @state() private _labels = new MediaTypeLabels();
  @state() private _index?: MediaIndexHealthDto;
  @state() private _notice?: { tone: "positive" | "warning" | "danger"; text: string };
  @state() private _busy = false;
  @state() private _sortId = "default";
  @state() private _typeFilter = "";
  @state() private _typeOptions: MediaTypeLabelDto[] = [];

  #getAuth = createAuthConfigLoader(this);
  #searchTimer?: number;
  #requestId = 0;

  override connectedCallback() {
    super.connectedCallback();
    const pending = takePendingCollectionFilter();
    if (pending) {
      const keys = Object.keys(pending.filter);
      const smart = SMART_COLLECTIONS.find((c) => c.id === pending.filter.smartCollection);
      this._source =
        smart && keys.length === 1
          ? { kind: "smart", id: smart.id }
          : { kind: "adhoc", label: pending.label, definition: pending.filter };
    }
    void this.#loadSaved();
    void this.#loadLabels();
    void this.#loadIndexStatus();
    void this.#load();
  }

  override disconnectedCallback() {
    super.disconnectedCallback();
    window.clearTimeout(this.#searchTimer);
  }

  async #loadLabels() {
    try {
      const labels = await fetchMediaTypeLabels(this.#getAuth);
      this._labels = new MediaTypeLabels(labels);
      this._typeOptions = labels.filter((l) => !l.isFolder);
    } catch {
      // Curated labels still apply.
    }
  }

  async #loadIndexStatus() {
    try {
      this._index = await fetchIndexStatus(this.#getAuth);
    } catch {
      this._index = undefined;
    }
  }

  async #loadSaved() {
    try {
      this._saved = await listSavedSearches(this.#getAuth);
    } catch {
      this._saved = [];
    }
  }

  async #load() {
    const requestId = ++this.#requestId;
    this._loading = true;
    this._error = undefined;
    try {
      const result = await queryMedia(
        this.#getAuth,
        buildCollectionQuery(this._source, this._page, this._pageSize, this._search, {
          sortId: this._sortId,
          mediaTypeAlias: this._typeFilter || null,
        }),
      );
      if (requestId !== this.#requestId) return;
      this._items = result.items ?? [];
      this._total = result.total ?? 0;
      const lastPage = pageCount(this._total, this._pageSize);
      if (this._page > lastPage) {
        this._page = lastPage;
        void this.#load();
      }
    } catch (error) {
      if (requestId !== this.#requestId) return;
      this._items = [];
      this._total = 0;
      this._error = describeError(error, "This collection could not be loaded.");
    } finally {
      if (requestId === this.#requestId) this._loading = false;
    }
  }

  #select(source: CollectionSource) {
    this._source = source;
    this._page = 1;
    this._selection = new Set();
    this._notice = undefined;
    void this.#load();
  }

  #isActive(source: CollectionSource): boolean {
    const current = this._source;
    if (current.kind === "smart" && source.kind === "smart") return current.id === source.id;
    if (current.kind === "saved" && source.kind === "saved") return current.searchKey === source.searchKey;
    return current.kind === "adhoc" && source.kind === "adhoc";
  }

  #onSearchInput(event: Event) {
    this._search = (event.target as HTMLInputElement).value ?? "";
    window.clearTimeout(this.#searchTimer);
    this.#searchTimer = window.setTimeout(() => {
      this._page = 1;
      void this.#load();
    }, 300);
  }

  #refine(patch: { sortId?: string; typeFilter?: string }) {
    if (patch.sortId !== undefined) this._sortId = patch.sortId;
    if (patch.typeFilter !== undefined) this._typeFilter = patch.typeFilter;
    this._page = 1;
    void this.#load();
  }

  async #preview(item: MediaQueryItemDto) {
    try {
      const value = await umbOpenModal(this, UMBFY_PREVIEW_MODAL, { data: { mediaKey: item.mediaKey } });
      if (value?.favoriteChanged) await this.#load();
    } catch {
      // Closed.
    }
  }

  #setView(view: ViewMode) {
    this._view = view;
    writeSetting(VIEW_KEY, view);
  }

  #setPageSize(event: Event) {
    const size = Number((event.target as HTMLSelectElement).value);
    this._pageSize = PAGE_SIZES.includes(size as (typeof PAGE_SIZES)[number]) ? size : 50;
    writeSetting(PAGE_SIZE_KEY, String(this._pageSize));
    this._page = 1;
    void this.#load();
  }

  #goToPage(event: Event) {
    const page = (event.target as HTMLElement & { current: number }).current;
    if (page && page !== this._page) {
      this._page = page;
      void this.#load();
    }
  }

  #toggle(key: string) {
    const next = new Set(this._selection);
    if (next.has(key)) next.delete(key);
    else next.add(key);
    this._selection = next;
  }

  #toggleAllOnPage() {
    const keys = this._items.map((item) => item.mediaKey);
    const allSelected = keys.every((key) => this._selection.has(key));
    const next = new Set(this._selection);
    for (const key of keys) {
      if (allSelected) next.delete(key);
      else next.add(key);
    }
    this._selection = next;
  }

  async #toggleFavorite(item: MediaQueryItemDto) {
    try {
      if (item.isFavorite) await removeFavorite(this.#getAuth, item.mediaKey);
      else await addFavorite(this.#getAuth, item.mediaKey);
      this._items = this._items.map((current) =>
        current.mediaKey === item.mediaKey ? { ...current, isFavorite: !item.isFavorite } : current,
      );
    } catch (error) {
      this._notice = { tone: "danger", text: describeError(error, "The favorite could not be updated.") };
    }
  }

  #report(result: MediaBulkOperationResultDto, verb: string) {
    const failed = result.failureCount;
    this._notice =
      failed === 0
        ? { tone: "positive", text: `${verb} ${result.successCount} item(s).` }
        : {
            tone: "warning",
            text: `${verb} ${result.successCount} of ${result.totalCount}. ${failed} could not be changed (no permission or no longer available).`,
          };
  }

  async #runBulk(action: () => Promise<MediaBulkOperationResultDto | void>, verb: string) {
    if (!this._selection.size) return;
    this._busy = true;
    try {
      const result = await action();
      if (result) this.#report(result, verb);
      this._selection = new Set();
      await this.#load();
    } catch (error) {
      this._notice = { tone: "danger", text: describeError(error, `${verb} failed.`) };
    } finally {
      this._busy = false;
    }
  }

  async #moveSelection() {
    let target: string | null | undefined;
    try {
      const value = await umbOpenModal(this, UMB_MEDIA_TREE_PICKER_MODAL, {
        data: { headline: "Move to folder", confirmLabel: "Move here", foldersOnly: true, multiple: false },
      });
      target = value?.selection?.[0];
    } catch {
      return; // Cancelled.
    }
    if (target === undefined) return;
    const keys = [...this._selection];
    await this.#runBulk(() => bulkMove(this.#getAuth, keys, target), "Moved");
  }

  async #renameSelection() {
    try {
      const value = await umbOpenModal(this, UMBFY_BULK_RENAME_MODAL, { data: { mediaKeys: [...this._selection] } });
      if (value?.result) {
        this.#report(value.result, "Renamed");
        this._selection = new Set();
        await this.#load();
      }
    } catch {
      // Closed without renaming.
    }
  }

  async #exportSelection() {
    try {
      await exportSelectionCsv(this.#getAuth, [...this._selection]);
    } catch (error) {
      this._notice = { tone: "danger", text: describeError(error, "The export failed.") };
    }
  }

  async #openImport() {
    try {
      const value = await umbOpenModal(this, UMBFY_FOLDER_IMPORT_MODAL, { data: {} });
      if (value?.operationKey) {
        this.#select({
          kind: "adhoc",
          label: "Imported media",
          definition: { importOperationKey: value.operationKey },
        });
      }
    } catch {
      // Closed.
    }
  }

  async #deleteSaved(search: MediaSavedSearchDto, event: Event) {
    event.stopPropagation();
    try {
      await deleteSavedSearch(this.#getAuth, search.searchKey);
      if (this._source.kind === "saved" && this._source.searchKey === search.searchKey) {
        this.#select({ kind: "smart", id: "recentlyUploaded" });
      }
      await this.#loadSaved();
    } catch (error) {
      this._notice = { tone: "danger", text: describeError(error, "The saved search could not be deleted.") };
    }
  }

  #openSaved(search: MediaSavedSearchDto) {
    let definition: Record<string, unknown> = {};
    try {
      definition = JSON.parse(search.definitionJson || "{}") as Record<string, unknown>;
    } catch {
      this._notice = { tone: "warning", text: `"${search.name}" could not be read. Delete it and save it again.` };
      return;
    }
    this.#select({ kind: "saved", searchKey: search.searchKey, name: search.name, definition });
  }

  #open(item: MediaQueryItemDto, event?: Event) {
    event?.preventDefault();
    navigateTo(editMediaPath(item.mediaKey));
  }

  override render() {
    return html`
      <div class="layout">
        ${this.#renderNav()}
        <section class="main" aria-busy=${this._loading ? "true" : "false"}>
          ${this.#renderHeader()} ${this.#renderIndexBanner()} ${this.#renderNotice()} ${this.#renderSelectionBar()}
          ${this.#renderBody()} ${this.#renderPagination()}
        </section>
      </div>
    `;
  }

  #renderNav() {
    return html`
      <nav class="nav" aria-label="Collections">
        <uui-button look="primary" class="import" label="Import media folder" @click=${() => this.#openImport()}>
          <uui-icon name="icon-folder"></uui-icon> Import folder
        </uui-button>
        <h3>Smart collections</h3>
        ${SMART_COLLECTIONS.map((collection) =>
          this.#navButton(
            { kind: "smart", id: collection.id },
            collection.label,
            collection.description,
            collection.icon,
          ),
        )}
        ${this._source.kind === "adhoc"
          ? html`<h3>Current filter</h3>
              ${this.#navButton(this._source, this._source.label, "Not saved", "icon-filter")}`
          : nothing}
        <h3>Saved searches</h3>
        ${this._saved.length
          ? this._saved.map(
              (search) => html`
                <div class="saved">
                  ${this.#navButton(
                    { kind: "saved", searchKey: search.searchKey, name: search.name, definition: {} },
                    search.name,
                    undefined,
                    "icon-bookmark",
                    () => this.#openSaved(search),
                  )}
                  <uui-button
                    compact
                    look="secondary"
                    label=${`Delete saved search ${search.name}`}
                    title="Delete saved search"
                    @click=${(event: Event) => this.#deleteSaved(search, event)}
                    ><uui-icon name="icon-trash"></uui-icon
                  ></uui-button>
                </div>
              `,
            )
          : html`<p class="hint">Save filters from Browse to reuse them here.</p>`}
      </nav>
    `;
  }

  #navButton(source: CollectionSource, label: string, description: string | undefined, icon: string, onClick?: () => void) {
    const active = this.#isActive(source);
    return html`
      <button
        type="button"
        class=${active ? "nav-item active" : "nav-item"}
        aria-current=${active ? "page" : "false"}
        @click=${onClick ?? (() => this.#select(source))}
      >
        <uui-icon name=${icon}></uui-icon>
        <span class="nav-text">
          <strong>${label}</strong>
          ${description ? html`<small>${description}</small>` : nothing}
        </span>
      </button>
    `;
  }

  #renderHeader() {
    const definition =
      this._source.kind === "smart" ? SMART_COLLECTIONS.find((c) => c.id === (this._source as { id: SmartCollectionId }).id) : undefined;
    return html`
      <header class="header">
        <div class="title">
          <h2>${sourceTitle(this._source)}</h2>
          <span class="muted">${definition?.description ?? ""}</span>
        </div>
        <div class="tools">
          <uui-input
            label="Search this collection"
            placeholder="Search by name"
            .value=${this._search}
            @input=${this.#onSearchInput}
          >
            <uui-icon name="icon-search" slot="prepend"></uui-icon>
          </uui-input>
          <label class="select">
            <span class="sr-only">Sort</span>
            <select aria-label="Sort" @change=${(e: Event) => this.#refine({ sortId: (e.target as HTMLSelectElement).value })}>
              ${SORT_OPTIONS.map((o) => html`<option value=${o.id} ?selected=${o.id === this._sortId}>${o.label}</option>`)}
            </select>
          </label>
          <label class="select">
            <span class="sr-only">Media type</span>
            <select aria-label="Media type" @change=${(e: Event) => this.#refine({ typeFilter: (e.target as HTMLSelectElement).value })}>
              <option value="" ?selected=${!this._typeFilter}>All types</option>
              ${this._typeOptions.map(
                (t) => html`<option value=${t.alias} ?selected=${t.alias === this._typeFilter}>${this._labels.label(t.alias)}</option>`,
              )}
            </select>
          </label>
          <uui-button-group>
            <uui-button
              label="Grid view"
              title="Grid view"
              look=${this._view === "grid" ? "primary" : "secondary"}
              @click=${() => this.#setView("grid")}
              ><uui-icon name="icon-grid"></uui-icon
            ></uui-button>
            <uui-button
              label="Table view"
              title="Table view"
              look=${this._view === "table" ? "primary" : "secondary"}
              @click=${() => this.#setView("table")}
              ><uui-icon name="icon-table"></uui-icon
            ></uui-button>
          </uui-button-group>
          <uui-button label="Refresh" title="Refresh" look="secondary" @click=${() => this.#load()}
            ><uui-icon name="icon-refresh"></uui-icon
          ></uui-button>
        </div>
      </header>
    `;
  }

  #renderIndexBanner() {
    const index = this._index;
    // Only a running/queued rebuild affects what Collections can find; pending fingerprints only affect duplicates.
    if (!index || !index.enabled || (index.rebuildState !== "Running" && index.rebuildState !== "Pending")) return nothing;
    const progress =
      index.rebuildState === "Running" && index.total > 0
        ? ` (${index.processed.toLocaleString()} of ${index.total.toLocaleString()} checked)`
        : "";
    return html`
      <div class="banner" role="status">
        <uui-icon name="icon-time"></uui-icon>
        <span>
          The media index is still being built${progress}. Collections may be incomplete until it finishes; this
          runs in the background.
        </span>
        <uui-button compact look="secondary" label="Open Insights" @click=${() => navigateTo("section/media/view/umbfy-insights")}
          >Index health</uui-button
        >
      </div>
    `;
  }

  #renderNotice() {
    if (!this._notice) return nothing;
    return html`
      <div class="notice ${this._notice.tone}" role="status">
        <span>${this._notice.text}</span>
        <uui-button compact label="Dismiss" @click=${() => (this._notice = undefined)}
          ><uui-icon name="icon-wrong"></uui-icon
        ></uui-button>
      </div>
    `;
  }

  #renderSelectionBar() {
    const count = this._selection.size;
    if (!count) return nothing;
    return html`
      <div class="selection" role="toolbar" aria-label="Bulk actions">
        <strong>${count} selected</strong>
        <uui-button look="secondary" label="Add to favorites" ?disabled=${this._busy}
          @click=${() => this.#runBulk(() => bulkAddFavorites(this.#getAuth, [...this._selection]), "Added to favorites")}
          ><uui-icon name="icon-star"></uui-icon> Favorite</uui-button
        >
        <uui-button look="secondary" label="Remove from favorites" ?disabled=${this._busy}
          @click=${() =>
            this.#runBulk(() => bulkRemoveFavorites(this.#getAuth, [...this._selection]), "Removed from favorites")}
          >Unfavorite</uui-button
        >
        <uui-button look="secondary" label="Rename" ?disabled=${this._busy} @click=${() => this.#renameSelection()}
          ><uui-icon name="icon-edit"></uui-icon> Rename</uui-button
        >
        <uui-button look="secondary" label="Move" ?disabled=${this._busy} @click=${() => this.#moveSelection()}
          ><uui-icon name="icon-enter"></uui-icon> Move</uui-button
        >
        <uui-button look="secondary" label="Export CSV" ?disabled=${this._busy} @click=${() => this.#exportSelection()}
          ><uui-icon name="icon-download-alt"></uui-icon> Export CSV</uui-button
        >
        <span class="spacer"></span>
        <uui-button look="placeholder" label="Clear selection" @click=${() => (this._selection = new Set())}
          >Clear</uui-button
        >
      </div>
    `;
  }

  #renderBody() {
    if (this._loading && !this._items.length) {
      return html`<div class="state"><uui-loader></uui-loader></div>`;
    }
    if (this._error) {
      return html`
        <div class="state error" role="alert">
          <uui-icon name="icon-alert"></uui-icon>
          <p>${this._error}</p>
          <uui-button look="primary" label="Try again" @click=${() => this.#load()}>Try again</uui-button>
        </div>
      `;
    }
    if (!this._items.length) {
      return this.#renderEmpty();
    }
    return this._view === "grid" ? this.#renderGrid() : this.#renderTable();
  }

  #renderEmpty() {
    if (this._search.trim()) {
      return html`<div class="state">
        <uui-icon name="icon-search"></uui-icon>
        <h3>No matches for "${this._search.trim()}"</h3>
        <p>Try a shorter name or clear the search.</p>
      </div>`;
    }
    const definition =
      this._source.kind === "smart" ? SMART_COLLECTIONS.find((c) => c.id === (this._source as { id: SmartCollectionId }).id) : undefined;
    return html`<div class="state">
      <uui-icon name=${definition?.icon ?? "icon-filter"}></uui-icon>
      <h3>${definition?.emptyTitle ?? "No media matched"}</h3>
      <p>${definition?.emptyText ?? "No media you can access matches this filter."}</p>
    </div>`;
  }

  #renderGrid() {
    return html`
      <div class="grid">
        ${repeat(
          this._items,
          (item) => item.mediaKey,
          (item) => {
            const selected = this._selection.has(item.mediaKey);
            return html`
              <article class=${selected ? "card selected" : "card"}>
                <a class="thumb" href=${editMediaPath(item.mediaKey)} @click=${(e: Event) => this.#open(item, e)}
                  aria-label=${`Open ${item.name}`}>
                  <umb-imaging-thumbnail
                    .unique=${item.mediaKey}
                    .width=${360}
                    .height=${270}
                    mode="Crop"
                    .icon=${this._labels.icon(item.mediaTypeAlias)}
                    .alt=${item.name}
                    loading="lazy"
                  ></umb-imaging-thumbnail>
                </a>
                <uui-checkbox
                  class="check"
                  label=${`Select ${item.name}`}
                  ?checked=${selected}
                  @change=${() => this.#toggle(item.mediaKey)}
                ><span class="sr-only">${`Select ${item.name}`}</span></uui-checkbox>
                <button
                  type="button"
                  class=${item.isFavorite ? "fav on" : "fav"}
                  aria-pressed=${item.isFavorite ? "true" : "false"}
                  title=${item.isFavorite ? "Remove from favorites" : "Add to favorites"}
                  @click=${() => this.#toggleFavorite(item)}
                >
                  <uui-icon name=${item.isFavorite ? "icon-star" : "icon-favorite"}></uui-icon>
                </button>
                <div class="meta">
                  <button type="button" class="preview-link" title="Quick preview" @click=${() => this.#preview(item)}>
                    <uui-icon name="icon-eye"></uui-icon><span class="sr-only">Preview ${item.name}</span>
                  </button>
                  <strong title=${item.name}>${item.name}</strong>
                  <span>${this._labels.label(item.mediaTypeAlias)} · ${formatMediaBytes(item.fileSizeBytes)}</span>
                  ${item.duplicateCount > 1
                    ? html`<uui-tag look="secondary" color="warning">${item.duplicateCount} copies</uui-tag>`
                    : nothing}
                </div>
              </article>
            `;
          },
        )}
      </div>
    `;
  }

  #renderTable() {
    const allSelected = this._items.length > 0 && this._items.every((item) => this._selection.has(item.mediaKey));
    return html`
      <div class="table-wrap">
        <table>
          <thead>
            <tr>
              <th class="col-check">
                <uui-checkbox label="Select all on this page" ?checked=${allSelected} @change=${() => this.#toggleAllOnPage()}><span class="sr-only">Select all on this page</span></uui-checkbox>
              </th>
              <th class="col-thumb"><span class="sr-only">Preview</span></th>
              <th>Name</th>
              <th>Type</th>
              <th>Size</th>
              <th>Dimensions</th>
              <th>Uploaded</th>
              <th class="col-fav"><span class="sr-only">Favorite</span></th>
            </tr>
          </thead>
          <tbody>
            ${repeat(
              this._items,
              (item) => item.mediaKey,
              (item) => html`
                <tr class=${this._selection.has(item.mediaKey) ? "selected" : ""}>
                  <td class="col-check">
                    <uui-checkbox label=${`Select ${item.name}`} ?checked=${this._selection.has(item.mediaKey)}
                      @change=${() => this.#toggle(item.mediaKey)}><span class="sr-only">${`Select ${item.name}`}</span></uui-checkbox>
                  </td>
                  <td class="col-thumb">
                    <umb-imaging-thumbnail .unique=${item.mediaKey} .width=${80} .height=${80} mode="Crop"
                      .icon=${this._labels.icon(item.mediaTypeAlias)} .alt=${item.name} loading="lazy"></umb-imaging-thumbnail>
                  </td>
                  <td>
                    <a href=${editMediaPath(item.mediaKey)} @click=${(e: Event) => this.#open(item, e)}>${item.name}</a>
                    <button type="button" class="preview-link inline" title="Quick preview" @click=${() => this.#preview(item)}>
                      <uui-icon name="icon-eye"></uui-icon><span class="sr-only">Preview ${item.name}</span>
                    </button>
                  </td>
                  <td>${this._labels.label(item.mediaTypeAlias)}${item.extension ? html` <span class="muted">.${item.extension}</span>` : nothing}</td>
                  <td>${formatMediaBytes(item.fileSizeBytes)}</td>
                  <td>${item.width && item.height ? `${item.width} × ${item.height}` : "—"}</td>
                  <td>${new Date(item.createDateUtc).toLocaleDateString()}</td>
                  <td class="col-fav">
                    <button type="button" class=${item.isFavorite ? "fav-inline on" : "fav-inline"}
                      aria-pressed=${item.isFavorite ? "true" : "false"}
                      title=${item.isFavorite ? "Remove from favorites" : "Add to favorites"}
                      @click=${() => this.#toggleFavorite(item)}>
                      <uui-icon name=${item.isFavorite ? "icon-star" : "icon-favorite"}></uui-icon>
                    </button>
                  </td>
                </tr>
              `,
            )}
          </tbody>
        </table>
      </div>
    `;
  }

  #renderPagination() {
    if (this._error || this._total === 0) return nothing;
    const pages = pageCount(this._total, this._pageSize);
    return html`
      <footer class="pager">
        <span class="muted">${describeRange(this._page, this._pageSize, this._total)}</span>
        ${pages > 1
          ? html`<uui-pagination .total=${pages} .current=${this._page} @change=${this.#goToPage}></uui-pagination>`
          : nothing}
        <label class="page-size">
          Per page
          <select @change=${this.#setPageSize}>
            ${PAGE_SIZES.map((size) => html`<option value=${size} ?selected=${size === this._pageSize}>${size}</option>`)}
          </select>
        </label>
      </footer>
    `;
  }

  static override styles = css`
    :host {
      display: block;
      height: 100%;
      box-sizing: border-box;
      padding: var(--uui-size-layout-1);
    }
    .layout {
      display: grid;
      grid-template-columns: 17rem minmax(0, 1fr);
      gap: var(--uui-size-layout-1);
      min-height: 100%;
    }
    @media (max-width: 900px) {
      .layout {
        grid-template-columns: 1fr;
      }
    }
    .nav {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
    }
    .nav .import {
      margin-bottom: var(--uui-size-space-3);
    }
    .nav h3 {
      margin: var(--uui-size-space-4) 0 var(--uui-size-space-1);
      font-size: var(--uui-type-small-size);
      text-transform: uppercase;
      letter-spacing: 0.05em;
      color: var(--uui-color-text-alt);
    }
    .nav-item {
      display: flex;
      gap: var(--uui-size-space-3);
      align-items: center;
      width: 100%;
      text-align: left;
      padding: var(--uui-size-space-2) var(--uui-size-space-3);
      border: 1px solid transparent;
      border-radius: var(--uui-border-radius);
      background: transparent;
      color: inherit;
      font: inherit;
      cursor: pointer;
    }
    .nav-item:hover {
      background: var(--uui-color-surface-emphasis);
    }
    .nav-item:focus-visible {
      outline: 2px solid var(--uui-color-focus);
    }
    .nav-item.active {
      background: var(--uui-color-current);
      color: var(--uui-color-current-contrast);
    }
    .nav-text {
      display: flex;
      flex-direction: column;
      min-width: 0;
    }
    .nav-text small {
      opacity: 0.75;
    }
    .saved {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-1);
    }
    .hint,
    .muted {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }
    .main {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-4);
      min-width: 0;
    }
    .header {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-4);
      justify-content: space-between;
      align-items: center;
    }
    .header h2 {
      margin: 0;
    }
    .title {
      display: flex;
      flex-direction: column;
    }
    .tools {
      display: flex;
      gap: var(--uui-size-space-2);
      align-items: center;
    }
    .banner,
    .notice,
    .selection {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      padding: var(--uui-size-space-3) var(--uui-size-space-4);
      border-radius: var(--uui-border-radius);
      border: 1px solid var(--uui-color-border);
      background: var(--uui-color-surface);
    }
    .banner {
      border-color: var(--uui-color-warning);
    }
    .notice.positive {
      border-color: var(--uui-color-positive);
    }
    .notice.warning {
      border-color: var(--uui-color-warning);
    }
    .notice.danger {
      border-color: var(--uui-color-danger);
    }
    .notice span,
    .banner span {
      flex: 1;
    }
    .selection {
      position: sticky;
      top: 0;
      z-index: 2;
      flex-wrap: wrap;
      background: var(--uui-color-selected);
      color: var(--uui-color-selected-contrast);
      border-color: var(--uui-color-selected);
    }
    .spacer {
      flex: 1;
    }
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(180px, 1fr));
      gap: var(--uui-size-space-4);
    }
    .card {
      position: relative;
      display: flex;
      flex-direction: column;
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      overflow: hidden;
    }
    .card.selected {
      outline: 2px solid var(--uui-color-selected);
    }
    .thumb {
      display: block;
      aspect-ratio: 4 / 3;
      background: var(--uui-color-surface-alt);
    }
    .thumb umb-imaging-thumbnail {
      width: 100%;
      height: 100%;
    }
    .check {
      position: absolute;
      top: var(--uui-size-space-2);
      left: var(--uui-size-space-2);
      background: var(--uui-color-surface);
      border-radius: var(--uui-border-radius);
      padding: 2px;
    }
    .fav,
    .fav-inline {
      border: 0;
      background: var(--uui-color-surface);
      color: var(--uui-color-text-alt);
      border-radius: 50%;
      width: 28px;
      height: 28px;
      display: inline-flex;
      align-items: center;
      justify-content: center;
      cursor: pointer;
    }
    .fav {
      position: absolute;
      top: var(--uui-size-space-2);
      right: var(--uui-size-space-2);
    }
    .fav.on,
    .fav-inline.on {
      color: var(--uui-color-warning-emphasis, #d4a017);
    }
    .select select {
      padding: var(--uui-size-space-2);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      color: inherit;
      font: inherit;
      max-width: 12rem;
    }
    .tools {
      flex-wrap: wrap;
    }
    .preview-link {
      border: 0;
      background: transparent;
      color: var(--uui-color-interactive);
      cursor: pointer;
      padding: 0;
    }
    .meta .preview-link {
      position: absolute;
      right: var(--uui-size-space-3);
      bottom: var(--uui-size-space-3);
    }
    .preview-link.inline {
      margin-left: var(--uui-size-space-2);
      vertical-align: middle;
    }
    .meta {
      position: relative;
      display: flex;
      flex-direction: column;
      gap: 2px;
      padding: var(--uui-size-space-3);
      min-width: 0;
    }
    .meta strong {
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }
    .meta span {
      color: var(--uui-color-text-alt);
      font-size: var(--uui-type-small-size);
    }
    .table-wrap {
      overflow-x: auto;
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
    }
    table {
      width: 100%;
      border-collapse: collapse;
    }
    th,
    td {
      text-align: left;
      padding: var(--uui-size-space-2) var(--uui-size-space-3);
      border-bottom: 1px solid var(--uui-color-border);
      vertical-align: middle;
    }
    th {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
      font-weight: 600;
    }
    tr.selected {
      background: var(--uui-color-surface-emphasis);
    }
    .col-check,
    .col-fav {
      width: 2.5rem;
    }
    .col-thumb {
      width: 48px;
    }
    .col-thumb umb-imaging-thumbnail {
      width: 40px;
      height: 40px;
      display: block;
    }
    td a {
      color: inherit;
      font-weight: 600;
    }
    .pager {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: var(--uui-size-space-3);
    }
    .page-size {
      display: flex;
      gap: var(--uui-size-space-2);
      align-items: center;
      font-size: var(--uui-type-small-size);
    }
    .page-size select {
      padding: var(--uui-size-space-1) var(--uui-size-space-2);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      color: inherit;
    }
    .state {
      display: flex;
      flex-direction: column;
      align-items: center;
      text-align: center;
      gap: var(--uui-size-space-2);
      padding: var(--uui-size-layout-2) var(--uui-size-layout-1);
      border: 1px dashed var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      color: var(--uui-color-text-alt);
    }
    .state uui-icon {
      font-size: 2rem;
    }
    .state h3 {
      margin: 0;
      color: var(--uui-color-text);
    }
    .state p {
      margin: 0;
      max-width: 32rem;
    }
    .state.error {
      color: var(--uui-color-danger);
      border-color: var(--uui-color-danger);
    }
    .sr-only {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip: rect(0 0 0 0);
    }
  `;
}

export default UmbfyMediaOrderCollectionsElement;
export { UmbfyMediaOrderCollectionsElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-collections": UmbfyMediaOrderCollectionsElement;
  }
}
