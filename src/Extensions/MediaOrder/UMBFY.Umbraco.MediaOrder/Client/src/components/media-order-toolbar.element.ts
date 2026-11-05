import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import type { UmbMediaCollectionFilterModel } from "@umbraco-cms/backoffice/media";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { createAuthConfigLoader } from "../api/auth.js";
import { loadMediaOrderConfiguration } from "../compatibility/configuration.js";
import { getSortOptionLabel } from "../sorting/media-sort.defaults.js";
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

@customElement("umbfy-media-order-toolbar")
export class UmbfyMediaOrderToolbarElement extends UmbLitElement {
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
  private _capabilities: MediaSortCapabilities = createDefaultCapabilities();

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

  override render() {
    if (!this._ready || !this._configuration) {
      return html``;
    }

    const fieldLabel = getSortOptionLabel(this._field);
    const directionLabel = this._direction === "asc" ? "Sort ascending" : "Sort descending";
    const directionSymbol = this._direction === "asc" ? "↑" : "↓";

    return html`
      <div class="toolbar" role="group" aria-label="Media toolbar">
        <div class="right">
          <umb-collection-filter-field></umb-collection-filter-field>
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
        </div>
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

    .toolbar,
    .right {
      display: flex;
      align-items: center;
      min-width: 0;
      width: 100%;
      flex: 1 1 auto;
      gap: var(--uui-size-space-2);
    }

    umb-collection-filter-field {
      flex: 1 1 auto;
      min-width: 12rem;
    }

    uui-button {
      flex: 0 0 auto;
    }
  `;
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-toolbar": UmbfyMediaOrderToolbarElement;
  }
}
