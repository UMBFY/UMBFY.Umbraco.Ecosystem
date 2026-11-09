import { css, customElement, html, property, state } from "@umbraco-cms/backoffice/external/lit";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import type { UmbMediaCollectionFilterModel } from "@umbraco-cms/backoffice/media";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { createAuthConfigLoader } from "../api/auth.js";
import { createSavedSearch } from "../api/media-order-api.js";
import { loadMediaOrderConfiguration } from "../compatibility/configuration.js";
import {
  chipLabels,
  clear as clearFilter,
  createEmptyMediaFilter,
  isEmpty as isFilterEmpty,
  toQueryRequest,
  type MediaAspectRatio,
  type MediaFilterState,
} from "../filtering/media-filter.model.js";
import { UMBFY_FOLDER_IMPORT_MODAL, UMBFY_SAVE_SEARCH_MODAL } from "../modals/tokens.js";
import { getSortOptionLabel } from "../sorting/media-sort.defaults.js";
import { COLLECTIONS_VIEW_PATH, navigateTo, openCollectionsWith } from "../utils/navigation.js";
import {
  applyCollectionSort,
  canSortByField,
  createDefaultCapabilities,
  createNewestFirstSortState,
  createSortState,
  extractConfiguredAliases,
  isManagedSortApplied,
  persistSortState,
  resolveInitialSortState,
  toggleSortDirection,
  UMB_MEDIA_COLLECTION_CONTEXT,
  type MediaCollectionContext,
  type MediaSortCapabilities,
} from "../sorting/media-sort.service.js";
import type {
  MediaOrderConfiguration,
  MediaSortDirection,
  MediaSortField,
} from "../sorting/media-sort.model.js";

/**
 * Browse vs Collections filtering:
 * Collections uses the Media Order query API fully (saved searches / smart collections).
 * Browse keeps native Umbraco collection search + sort. Advanced filter fields cannot be
 * applied via native collection filtering — store draft state here, surface chips, and
 * POST a saved search ("Apply in Collections" / Save search) for Collections to run.
 */
@customElement("umbfy-media-order-toolbar")
export class UmbfyMediaOrderToolbarElement extends UmbLitElement {
  /** Folder currently shown in Browse (null = Media root); the default destination for folder import. */
  @property({ attribute: false })
  folderKey: string | null = null;

  @state()
  private _configuration?: MediaOrderConfiguration;

  @state()
  private _field: MediaSortField = "createDate";

  @state()
  private _direction: MediaSortDirection = "desc";

  @state()
  private _ready = false;

  @state()
  private _popoverOpen = false;

  @state()
  private _filtersPopoverOpen = false;

  @state()
  private _capabilities: MediaSortCapabilities = createDefaultCapabilities();

  @state()
  private _filter: MediaFilterState = createEmptyMediaFilter();

  @state()
  private _filterSavedMessage?: string;

  #collectionContext?: MediaCollectionContext;
  #initializedForContext = false;
  #getAuth = createAuthConfigLoader(this);

  constructor() {
    super();

    void loadMediaOrderConfiguration(this.#getAuth).then((configuration) => {
      this._configuration = configuration;
      this.#refreshCapabilities();
      this.#tryInitializeSort();
    });

    this.consumeContext(UMB_MEDIA_COLLECTION_CONTEXT, (context) => {
      this.#collectionContext = context;
      this.#initializedForContext = false;

      if (!context) {
        this._ready = false;
        return;
      }

      this.observe(
        context.filter,
        (filter) => {
          const typed = filter as Partial<UmbMediaCollectionFilterModel>;
          this.#refreshCapabilities(typed);
          if (!this.#initializedForContext) {
            this.#tryInitializeSort(typed);
            return;
          }

          if (typed.orderBy && canSortByField(typed.orderBy, this._capabilities)) {
            this._field = typed.orderBy as MediaSortField;
            this._direction = typed.orderDirection === "asc" ? "asc" : "desc";
          }
        },
        "umbfyMediaOrderToolbarFilterObserver",
      );

      this.observe(
        context.userDefinedProperties,
        (properties) => {
          this.#refreshCapabilities(undefined, properties ?? []);
        },
        "umbfyMediaOrderToolbarColumnsObserver",
      );
    });
  }

  #refreshCapabilities(
    filter?: Partial<UmbMediaCollectionFilterModel>,
    userDefinedProperties?: ReadonlyArray<{ alias: string }>,
  ) {
    this._capabilities = createDefaultCapabilities(
      extractConfiguredAliases(filter, userDefinedProperties),
      undefined,
      this._configuration?.features.metadataIndexing ?? true,
    );
  }

  #tryInitializeSort(currentFilter?: Partial<UmbMediaCollectionFilterModel>) {
    if (!this.#collectionContext || !this._configuration || this.#initializedForContext) {
      return;
    }

    if (currentFilter && isManagedSortApplied(currentFilter, this._capabilities)) {
      this._field = currentFilter.orderBy as MediaSortField;
      this._direction = currentFilter.orderDirection === "asc" ? "asc" : "desc";
      this._ready = true;
      this.#initializedForContext = true;
      return;
    }

    const initialState = resolveInitialSortState(
      this._configuration,
      this._capabilities,
      currentFilter,
    );

    this._field = initialState.field;
    this._direction = initialState.direction;

    if (initialState.shouldApply) {
      applyCollectionSort(this.#collectionContext, initialState, this._capabilities);
      persistSortState(this._configuration, initialState, this._capabilities);
    }

    this._ready = true;
    this.#initializedForContext = true;
  }

  #onUploadComplete = () => {
    if (!this.#collectionContext || !this._configuration) {
      return;
    }

    const newestFirst = createNewestFirstSortState();
    applyCollectionSort(this.#collectionContext, newestFirst, this._capabilities);
    this._field = newestFirst.field;
    this._direction = newestFirst.direction;
    persistSortState(this._configuration, newestFirst, this._capabilities);
  };

  triggerUploadRefresh() {
    this.#onUploadComplete();
  }

  #onPopoverToggle(event: Event) {
    const toggleEvent = event as ToggleEvent;
    this._popoverOpen = toggleEvent.newState === "open";
  }

  #onFiltersPopoverToggle(event: Event) {
    const toggleEvent = event as ToggleEvent;
    this._filtersPopoverOpen = toggleEvent.newState === "open";
  }

  #selectField(field: MediaSortField) {
    if (!canSortByField(field, this._capabilities)) {
      return;
    }

    this.#updateSort(createSortState(field));
    this._popoverOpen = false;
    const popover = this.shadowRoot?.getElementById("umbfy-media-order-field-popover") as
      | (HTMLElement & { hidePopover?: () => void })
      | null;
    popover?.hidePopover?.();
  }

  #handleDirectionToggle() {
    if (!canSortByField(this._field, this._capabilities)) {
      return;
    }

    this.#updateSort(createSortState(this._field, toggleSortDirection(this._direction)));
  }

  #updateSort(state: { field: MediaSortField; direction: MediaSortDirection }) {
    if (!this.#collectionContext || !this._configuration) {
      return;
    }

    if (!applyCollectionSort(this.#collectionContext, state, this._capabilities)) {
      return;
    }

    this._field = state.field;
    this._direction = state.direction;
    persistSortState(this._configuration, state, this._capabilities);
  }

  #resetSort() {
    if (!this._configuration) {
      return;
    }

    const defaults = createSortState(
      this._configuration.defaultSortField,
      this._configuration.defaultSortDirection,
    );
    this.#updateSort(defaults);
  }

  #patchFilter(patch: Partial<MediaFilterState>) {
    this._filter = { ...this._filter, ...patch };
    this._filterSavedMessage = undefined;
    this.dispatchEvent(
      new CustomEvent("umbfy-media-order:filters-changed", {
        detail: { filter: this._filter },
        bubbles: true,
        composed: true,
      }),
    );
  }

  #clearFilters() {
    this._filter = clearFilter();
    this._filterSavedMessage = undefined;
    this.dispatchEvent(
      new CustomEvent("umbfy-media-order:filters-changed", {
        detail: { filter: this._filter },
        bubbles: true,
        composed: true,
      }),
    );
  }

  #parseOptionalNumber(raw: string): number | null {
    const trimmed = raw.trim();
    if (!trimmed) {
      return null;
    }
    const value = Number(trimmed);
    return Number.isFinite(value) ? value : null;
  }

  async #persistSavedSearch(name: string): Promise<boolean> {
    try {
      await createSavedSearch(this.#getAuth, name, JSON.stringify(toQueryRequest(this._filter)));
      this._filterSavedMessage = `Saved “${name}”. Find it in Collections → Saved searches.`;
      return true;
    } catch (error) {
      this._filterSavedMessage =
        (error as { status?: number }).status === 409
          ? "A saved search with that name already exists."
          : "The search could not be saved. Try again.";
      return false;
    }
  }

  async #saveSearch() {
    if (isFilterEmpty(this._filter)) {
      this._filterSavedMessage = "Set at least one filter before saving.";
      return;
    }

    let name: string | undefined;
    try {
      name = (await umbOpenModal(this, UMBFY_SAVE_SEARCH_MODAL, { data: { suggestedName: chipLabels(this._filter).join(", ").slice(0, 100) } }))?.name;
    } catch {
      return; // Cancelled.
    }
    if (!name?.trim()) {
      return;
    }

    await this.#persistSavedSearch(name.trim());
  }

  /** Runs the current filters in Collections once, without creating a saved search. */
  #applyInCollections() {
    if (isFilterEmpty(this._filter)) {
      this._filterSavedMessage = "Set at least one filter before applying.";
      return;
    }

    const request = toQueryRequest(this._filter) as Record<string, unknown>;
    if (this.folderKey) {
      request.folderKey = this.folderKey;
      request.includeDescendants = true;
    }
    openCollectionsWith(request, "Browse filters");
  }

  #toggleFavoritesOnly() {
    this.#patchFilter({ favoritesOnly: !this._filter.favoritesOnly });
  }

  #openCollections() {
    navigateTo(COLLECTIONS_VIEW_PATH);
  }

  async #importFolder() {
    try {
      const value = await umbOpenModal(this, UMBFY_FOLDER_IMPORT_MODAL, { data: { destinationKey: this.folderKey } });
      if (value?.operationKey) {
        openCollectionsWith({ importOperationKey: value.operationKey }, "Imported media");
      }
    } catch {
      // Closed.
    }
  }

  #renderFilterChips() {
    const labels = chipLabels(this._filter);
    if (!labels.length) {
      return null;
    }

    return html`
      <div class="chips" role="list" aria-label="Active filters">
        ${labels.map((label) => html`<span class="chip" role="listitem">${label}</span>`)}
        <uui-button look="secondary" compact label="Clear filters" @click=${() => this.#clearFilters()}>
          Clear filters
        </uui-button>
      </div>
    `;
  }

  #renderAdvancedFilters() {
    if (!this._configuration?.features.advancedFilters) {
      return null;
    }

    return html`
      <uui-button
        data-mark="button:filters"
        look="outline"
        color="default"
        label="Filters"
        title="Advanced filters"
        aria-label="Advanced filters"
        popovertarget="umbfy-media-order-filters-popover"
      >
        Filters
        <uui-symbol-expand .open=${this._filtersPopoverOpen}></uui-symbol-expand>
      </uui-button>
      <uui-popover-container
        id="umbfy-media-order-filters-popover"
        placement="bottom-start"
        @toggle=${this.#onFiltersPopoverToggle}
      >
        <umb-popover-layout>
          <div class="filters-panel">
            <label>
              Extension
              <input
                type="text"
                placeholder="jpg, png"
                .value=${this._filter.extension}
                @input=${(e: Event) =>
                  this.#patchFilter({ extension: (e.target as HTMLInputElement).value })}
              />
            </label>
            <label>
              Media type
              <input
                type="text"
                placeholder="Image, File"
                .value=${this._filter.mediaType}
                @input=${(e: Event) =>
                  this.#patchFilter({ mediaType: (e.target as HTMLInputElement).value })}
              />
            </label>
            <div class="row">
              <label>
                Min size (bytes)
                <input
                  type="number"
                  min="0"
                  .value=${this._filter.minFileSizeBytes == null
                    ? ""
                    : String(this._filter.minFileSizeBytes)}
                  @input=${(e: Event) =>
                    this.#patchFilter({
                      minFileSizeBytes: this.#parseOptionalNumber(
                        (e.target as HTMLInputElement).value,
                      ),
                    })}
                />
              </label>
              <label>
                Max size (bytes)
                <input
                  type="number"
                  min="0"
                  .value=${this._filter.maxFileSizeBytes == null
                    ? ""
                    : String(this._filter.maxFileSizeBytes)}
                  @input=${(e: Event) =>
                    this.#patchFilter({
                      maxFileSizeBytes: this.#parseOptionalNumber(
                        (e.target as HTMLInputElement).value,
                      ),
                    })}
                />
              </label>
            </div>
            <label>
              Aspect ratio
              <select
                .value=${this._filter.aspectRatio}
                @change=${(e: Event) =>
                  this.#patchFilter({
                    aspectRatio: (e.target as HTMLSelectElement).value as MediaAspectRatio,
                  })}
              >
                <option value="any">Any</option>
                <option value="landscape">Landscape</option>
                <option value="portrait">Portrait</option>
                <option value="square">Square</option>
              </select>
            </label>
            <div class="toggles">
              <label class="toggle">
                <input
                  type="checkbox"
                  .checked=${this._filter.favoritesOnly}
                  @change=${(e: Event) =>
                    this.#patchFilter({
                      favoritesOnly: (e.target as HTMLInputElement).checked,
                    })}
                />
                Favorites only
              </label>
              <label class="toggle">
                <input
                  type="checkbox"
                  .checked=${this._filter.missingMetadataOnly}
                  @change=${(e: Event) =>
                    this.#patchFilter({
                      missingMetadataOnly: (e.target as HTMLInputElement).checked,
                    })}
                />
                Missing metadata
              </label>
              <label class="toggle">
                <input
                  type="checkbox"
                  .checked=${this._filter.exactDuplicatesOnly}
                  @change=${(e: Event) =>
                    this.#patchFilter({
                      exactDuplicatesOnly: (e.target as HTMLInputElement).checked,
                    })}
                />
                Exact duplicates
              </label>
              <label class="toggle">
                <input
                  type="checkbox"
                  .checked=${this._filter.animatedOnly}
                  @change=${(e: Event) =>
                    this.#patchFilter({
                      animatedOnly: (e.target as HTMLInputElement).checked,
                    })}
                />
                Animated only
              </label>
            </div>
            <div class="filter-actions">
              <uui-button
                look="primary"
                label="Apply in Collections"
                @click=${() => this.#applyInCollections()}
              >
                Apply in Collections
              </uui-button>
              <uui-button look="secondary" label="Save search" @click=${() => this.#saveSearch()}>
                Save search
              </uui-button>
            </div>
          </div>
        </umb-popover-layout>
      </uui-popover-container>
    `;
  }

  override render() {
    if (!this._ready || !this._configuration) {
      return html``;
    }

    const fieldLabel = getSortOptionLabel(this._field);
    const directionLabel = this._direction === "asc" ? "Sort ascending" : "Sort descending";
    const directionSymbol = this._direction === "asc" ? "↑" : "↓";
    const showFavorites = this._configuration.features.favorites;

    return html`
      <div class="toolbar" role="group" aria-label="Media toolbar">
        <div class="right">
          <umb-collection-filter-field></umb-collection-filter-field>
          ${this.#renderAdvancedFilters()}
          ${showFavorites
            ? html`
                <uui-button
                  data-mark="button:favorites-filter"
                  look=${this._filter.favoritesOnly ? "primary" : "outline"}
                  color="default"
                  label="Favorites only"
                  title="Favorites only"
                  @click=${() => this.#toggleFavoritesOnly()}
                >
                  ★
                </uui-button>
              `
            : null}
          <uui-button
            data-mark="button:sort-field"
            look="outline"
            color="default"
            label="Sort media by"
            title="Sort media by"
            aria-label="Sort media by"
            popovertarget="umbfy-media-order-field-popover"
          >
            Sort: ${fieldLabel}
            <uui-symbol-expand .open=${this._popoverOpen}></uui-symbol-expand>
          </uui-button>
          <uui-popover-container
            id="umbfy-media-order-field-popover"
            placement="bottom-start"
            @toggle=${this.#onPopoverToggle}
          >
            <umb-popover-layout>
              ${this._configuration.sortOptions.map((option) => {
                const enabled = canSortByField(option.field, this._capabilities);
                return html`
                  <uui-menu-item
                    label=${option.label}
                    ?active=${option.field === this._field}
                    ?disabled=${!enabled}
                    @click-label=${() => this.#selectField(option.field)}
                  ></uui-menu-item>
                `;
              })}
            </umb-popover-layout>
          </uui-popover-container>
          <uui-button
            data-mark="button:sort-direction"
            look="outline"
            color="default"
            label=${directionLabel}
            title=${directionLabel}
            aria-label=${directionLabel}
            ?disabled=${!canSortByField(this._field, this._capabilities)}
            @click=${this.#handleDirectionToggle}
          >
            ${directionSymbol}
          </uui-button>
          <uui-button
            data-mark="button:reset-sort"
            look="outline"
            color="default"
            label="Reset sort"
            title="Reset sort"
            @click=${() => this.#resetSort()}
          >
            Reset sort
          </uui-button>
          <uui-button
            data-mark="button:import-folder"
            look="secondary"
            label="Import a folder into this location"
            title="Import a folder into this location"
            @click=${() => this.#importFolder()}
          >
            <uui-icon name="icon-folder"></uui-icon> Import folder
          </uui-button>
          <uui-button
            data-mark="button:open-collections"
            look="secondary"
            label="Open Collections"
            title="Open Collections"
            @click=${() => this.#openCollections()}
          >
            Open Collections
          </uui-button>
        </div>
        ${this.#renderFilterChips()}
        ${this._filterSavedMessage
          ? html`<div class="message" role="status">${this._filterSavedMessage}</div>`
          : null}
      </div>
    `;
  }

  static override styles = css`
    :host {
      display: flex;
      min-width: 0;
      width: 100%;
      flex: 1 1 auto;
    }

    .toolbar {
      display: flex;
      flex-direction: column;
      align-items: stretch;
      min-width: 0;
      width: 100%;
      flex: 1 1 auto;
      gap: var(--uui-size-space-2);
    }

    .right {
      display: flex;
      align-items: center;
      min-width: 0;
      width: 100%;
      flex: 1 1 auto;
      gap: var(--uui-size-space-2);
      flex-wrap: wrap;
    }

    umb-collection-filter-field {
      flex: 1 1 auto;
      min-width: 12rem;
    }

    uui-button {
      flex: 0 0 auto;
    }

    .chips {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-1);
      align-items: center;
    }

    .chip {
      font-size: var(--uui-type-small-size);
      padding: 0 var(--uui-size-space-2);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface-alt);
    }

    .message {
      font-size: var(--uui-type-small-size);
      opacity: 0.85;
    }

    .filters-panel {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-2);
      padding: var(--uui-size-space-3);
      min-width: 16rem;
      max-width: 22rem;
    }

    .filters-panel label {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
      font-size: var(--uui-type-small-size);
    }

    .filters-panel input,
    .filters-panel select {
      padding: var(--uui-size-space-1) var(--uui-size-space-2);
      border: 1px solid var(--uui-color-border);
      border-radius: var(--uui-border-radius);
      background: var(--uui-color-surface);
      color: inherit;
    }

    .row {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: var(--uui-size-space-2);
    }

    .toggles {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-1);
    }

    .toggle {
      flex-direction: row !important;
      align-items: center;
      gap: var(--uui-size-space-2) !important;
    }

    .filter-actions {
      display: flex;
      flex-wrap: wrap;
      gap: var(--uui-size-space-2);
      margin-top: var(--uui-size-space-1);
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-toolbar": UmbfyMediaOrderToolbarElement;
  }
}
