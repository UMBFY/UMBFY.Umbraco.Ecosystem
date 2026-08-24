import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { UmbMediaCollectionFilterModel } from "@umbraco-cms/backoffice/media";
import { loadMediaOrderConfiguration } from "../compatibility/configuration.js";
import type { MediaOrderConfiguration, MediaSortDirection, MediaSortField } from "../sorting/media-sort.model.js";
import {
  applyCollectionSort,
  createSortState,
  isManagedSortApplied,
  MEDIA_COLLECTION_CONTEXT,
  persistSortState,
  resolveInitialSortState,
  toggleSortDirection,
} from "../sorting/media-sort.service.js";

@customElement("umbfy-media-order-sort")
export class UmbFyMediaOrderSortElement extends UmbLitElement {
  @state()
  private _configuration?: MediaOrderConfiguration;

  @state()
  private _field: MediaSortField = "createDate";

  @state()
  private _direction: MediaSortDirection = "desc";

  @state()
  private _ready = false;

  #collectionContext?: typeof MEDIA_COLLECTION_CONTEXT.TYPE;
  #initializedForContext = false;

  constructor() {
    super();

    void loadMediaOrderConfiguration().then((configuration) => {
      this._configuration = configuration;
      this.#tryInitializeSort();
    });

    this.consumeContext(MEDIA_COLLECTION_CONTEXT, (context) => {
      if (!context) {
        return;
      }

      this.#collectionContext = context;
      this.#initializedForContext = false;
      this.#observeFilter(context);
      this.#tryInitializeSort();
    });
  }

  #observeFilter(context: typeof MEDIA_COLLECTION_CONTEXT.TYPE) {
    this.observe(
      context.filter,
      () => {
        if (!this.#initializedForContext) {
          this.#tryInitializeSort();
        }
      },
      "_umbfyMediaOrderFilterObserver",
    );
  }

  #tryInitializeSort() {
    if (!this.#collectionContext || !this._configuration || this.#initializedForContext) {
      return;
    }

    const currentFilter = this.#readCurrentFilter();
    if (currentFilter && isManagedSortApplied(currentFilter)) {
      this._field = currentFilter.orderBy as MediaSortField;
      this._direction = currentFilter.orderDirection === "asc" ? "asc" : "desc";
      this._ready = true;
      this.#initializedForContext = true;
      return;
    }

    const initialState = resolveInitialSortState(this._configuration, currentFilter);
    this._field = initialState.field;
    this._direction = initialState.direction;
    applyCollectionSort(this.#collectionContext, initialState);
    persistSortState(this._configuration, initialState);
    this._ready = true;
    this.#initializedForContext = true;
  }

  #readCurrentFilter(): Partial<UmbMediaCollectionFilterModel> | undefined {
    const context = this.#collectionContext as unknown as {
      filter?: Partial<UmbMediaCollectionFilterModel>;
      _filter?: { getValue?: () => Partial<UmbMediaCollectionFilterModel> };
    };

    return context._filter?.getValue?.() ?? context.filter;
  }

  #handleFieldChange(event: Event) {
    const select = event.target as HTMLSelectElement;
    const field = select.value as MediaSortField;
    this.#updateSort(createSortState(field, this._field === field ? this._direction : undefined));
  }

  #handleDirectionToggle() {
    this.#updateSort(createSortState(this._field, toggleSortDirection(this._direction)));
  }

  #updateSort(state: { field: MediaSortField; direction: MediaSortDirection }) {
    if (!this.#collectionContext || !this._configuration) {
      return;
    }

    this._field = state.field;
    this._direction = state.direction;
    applyCollectionSort(this.#collectionContext, state);
    persistSortState(this._configuration, state);
  }

  override render() {
    if (!this._ready || !this._configuration) {
      return html``;
    }

    const directionLabel = this._direction === "asc" ? "Ascending" : "Descending";
    const directionSymbol = this._direction === "asc" ? "↑" : "↓";

    return html`
      <div class="sort-control" role="group" aria-label="Media sort options">
        <label class="sort-label" for="umbfy-media-order-field">Sort by:</label>
        <uui-select
          id="umbfy-media-order-field"
          label="Sort by"
          .value=${this._field}
          @change=${this.#handleFieldChange}
        >
          ${this._configuration.sortOptions.map(
            (option) => html`
              <uui-select-option .value=${option.field} label=${option.label}>
                ${option.label}
              </uui-select-option>
            `,
          )}
        </uui-select>
        <uui-button
          look="secondary"
          label=${`Sort direction: ${directionLabel}`}
          title=${`Sort direction: ${directionLabel}`}
          @click=${this.#handleDirectionToggle}
        >
          ${directionSymbol}
        </uui-button>
      </div>
    `;
  }

  static override styles = css`
    :host {
      display: inline-flex;
      align-items: center;
    }

    .sort-control {
      display: inline-flex;
      align-items: center;
      gap: var(--uui-size-space-2);
      flex-wrap: wrap;
    }

    .sort-label {
      color: var(--uui-color-text-alt);
      white-space: nowrap;
    }

    uui-select {
      min-width: 9rem;
    }
  `;
}

export default UmbFyMediaOrderSortElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-sort": UmbFyMediaOrderSortElement;
  }
}
