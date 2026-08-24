import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { UmbMediaCollectionFilterModel } from "@umbraco-cms/backoffice/media";
import { loadMediaOrderConfiguration } from "../compatibility/configuration.js";
import type { MediaOrderConfiguration, MediaSortDirection, MediaSortField } from "../sorting/media-sort.model.js";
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
  recoverFromInvalidOrderBy,
  resolveInitialSortState,
  toggleSortDirection,
  UMB_MEDIA_COLLECTION_CONTEXT,
  type MediaCollectionContext,
  type MediaSortCapabilities,
} from "../sorting/media-sort.service.js";

@customElement("umbfy-media-order-sort")
export class UmbFyMediaOrderSortElement extends UmbLitElement {
  @state()
  private _configuration?: MediaOrderConfiguration;

  @state()
  private _field: MediaSortField = "name";

  @state()
  private _direction: MediaSortDirection = "asc";

  @state()
  private _ready = false;

  @state()
  private _popoverOpen = false;

  @state()
  private _capabilities: MediaSortCapabilities = createDefaultCapabilities();

  #collectionContext?: MediaCollectionContext;
  #initializedForContext = false;
  #missingContextWarned = false;
  #collectionErrorObserverAttached = false;
  #repositionedInToolbar = false;
  #dropzone?: Element;
  #dropzoneObserver?: MutationObserver;

  override firstUpdated() {
    this.#repositionAfterSearchField();
    this.#bindUploadRefresh();
  }

  #repositionAfterSearchField() {
    if (this.#repositionedInToolbar) {
      return;
    }

    const toolbar = this.closest("umb-collection-toolbar");
    const searchSlot = toolbar?.querySelector("#slot");
    if (!toolbar || !searchSlot) {
      return;
    }

    // Native toolbar order is actions → search slot → view. Move sort after search.
    searchSlot.insertAdjacentElement("afterend", this);
    this.#repositionedInToolbar = true;
  }

  #bindUploadRefresh() {
    const collection = this.closest("umb-media-collection");
    if (!collection) {
      return;
    }

    if (!this.#dropzoneObserver) {
      this.#dropzoneObserver = new MutationObserver(() => this.#bindUploadRefresh());
      this.#dropzoneObserver.observe(collection, { childList: true, subtree: true });
    }

    const dropzone = collection.querySelector("umb-dropzone-media");
    if (!dropzone || dropzone === this.#dropzone) {
      return;
    }

    this.#unbindDropzone();
    this.#dropzone = dropzone;
    dropzone.addEventListener("submitted", this.#onUploadRefresh);
    dropzone.addEventListener("complete", this.#onUploadRefresh);
  }

  #unbindDropzone() {
    this.#dropzone?.removeEventListener("submitted", this.#onUploadRefresh);
    this.#dropzone?.removeEventListener("complete", this.#onUploadRefresh);
    this.#dropzone = undefined;
  }

  #unbindUploadRefresh() {
    this.#dropzoneObserver?.disconnect();
    this.#dropzoneObserver = undefined;
    this.#unbindDropzone();
  }

  #onUploadRefresh = () => {
    if (!this.#collectionContext || !this._configuration) {
      return;
    }

    const newestFirst = createNewestFirstSortState();
    if (!applyCollectionSort(this.#collectionContext, newestFirst, this._capabilities)) {
      this.#collectionContext.pagination.setCurrentPageNumber(1);
      void this.#collectionContext.loadCollection?.();
      return;
    }

    this._field = newestFirst.field;
    this._direction = newestFirst.direction;
    persistSortState(this._configuration, newestFirst, this._capabilities);
  };

  constructor() {
    super();

    void loadMediaOrderConfiguration().then((configuration) => {
      this._configuration = configuration;
      this.#tryInitializeSort();
    });

    this.consumeContext(UMB_MEDIA_COLLECTION_CONTEXT, (context) => {
      if (!context) {
        this.#collectionContext = undefined;
        this.#initializedForContext = false;
        this._ready = false;
        this.#warnMissingContext();
        return;
      }

      this.#collectionContext = context;
      this.#initializedForContext = false;
      this.#observeCollection(context);
      this.#tryInitializeSort();
      this.#bindUploadRefresh();
    });
  }

  #warnMissingContext() {
    if (this.#missingContextWarned) {
      return;
    }

    this.#missingContextWarned = true;
    console.warn(
      "[UMBFY.MediaOrder] UMB_MEDIA_COLLECTION_CONTEXT was not available; sort control is hidden.",
    );
  }

  #observeCollection(context: MediaCollectionContext) {
    this.observe(
      context.filter,
      (filter) => {
        const typed = filter as Partial<UmbMediaCollectionFilterModel>;
        this.#refreshCapabilities(typed);
        if (!this.#initializedForContext) {
          this.#tryInitializeSort(typed);
          return;
        }

        if (typed?.orderBy && canSortByField(typed.orderBy, this._capabilities)) {
          this._field = typed.orderBy as MediaSortField;
          this._direction = typed.orderDirection === "asc" ? "asc" : "desc";
        }
      },
      "_umbfyMediaOrderFilterObserver",
    );

    this.observe(
      context.userDefinedProperties,
      (properties) => {
        this.#refreshCapabilities(undefined, properties ?? []);
      },
      "_umbfyMediaOrderUserDefinedPropertiesObserver",
    );

    this.#attachCollectionErrorRecovery();
  }

  #refreshCapabilities(
    filter?: Partial<UmbMediaCollectionFilterModel>,
    userDefinedProperties?: ReadonlyArray<{ alias: string }>,
  ) {
    this._capabilities = createDefaultCapabilities(
      extractConfiguredAliases(filter, userDefinedProperties),
    );
  }

  #attachCollectionErrorRecovery() {
    if (this.#collectionErrorObserverAttached || typeof window === "undefined") {
      return;
    }

    this.#collectionErrorObserverAttached = true;
    window.addEventListener("unhandledrejection", this.#onUnhandledRejection);
    this.#patchFetchForOrderByRecovery();
  }

  #originalFetch?: typeof window.fetch;

  #patchFetchForOrderByRecovery() {
    if (this.#originalFetch || typeof window.fetch !== "function") {
      return;
    }

    this.#originalFetch = window.fetch.bind(window);
    window.fetch = async (...args: Parameters<typeof fetch>) => {
      const response = await this.#originalFetch!(...args);
      const requestUrl = typeof args[0] === "string" ? args[0] : args[0] instanceof Request ? args[0].url : String(args[0]);
      if (
        response.status === 400 &&
        /\/umbraco\/management\/api\/v1\/collection\/media/i.test(requestUrl)
      ) {
        try {
          const clone = response.clone();
          const body = await clone.text();
          if (body.includes("OrderByNotPartOfCollectionConfiguration")) {
            this.#recoverFromInvalidOrderBy();
          }
        } catch {
          // Ignore body parse failures; collection UI may still surface the error.
        }
      }

      return response;
    };
  }

  #recoverFromInvalidOrderBy() {
    if (!this.#collectionContext || !this._configuration) {
      return;
    }

    console.warn(
      "[UMBFY.MediaOrder] Recovering from OrderByNotPartOfCollectionConfiguration.",
    );
    const recovered = recoverFromInvalidOrderBy(
      this.#collectionContext,
      this._capabilities,
      this._configuration,
    );
    this._capabilities = createDefaultCapabilities(
      this._capabilities.configuredAliases,
      [],
    );
    this._field = recovered.field;
    this._direction = recovered.direction;
  }

  #onUnhandledRejection = (event: PromiseRejectionEvent) => {
    const reason = String(event.reason ?? "");
    if (!reason.includes("OrderByNotPartOfCollectionConfiguration")) {
      return;
    }

    this.#recoverFromInvalidOrderBy();
  };

  override disconnectedCallback(): void {
    window.removeEventListener("unhandledrejection", this.#onUnhandledRejection);
    if (this.#originalFetch) {
      window.fetch = this.#originalFetch;
      this.#originalFetch = undefined;
    }
    this.#unbindUploadRefresh();
    this.#collectionErrorObserverAttached = false;
    super.disconnectedCallback();
  }

  #tryInitializeSort(currentFilter?: Partial<UmbMediaCollectionFilterModel>) {
    if (!this.#collectionContext || !this._configuration || this.#initializedForContext) {
      return;
    }

    const filter = currentFilter;
    if (filter && isManagedSortApplied(filter, this._capabilities)) {
      this._field = filter.orderBy as MediaSortField;
      this._direction = filter.orderDirection === "asc" ? "asc" : "desc";
      this._ready = true;
      this.#initializedForContext = true;
      return;
    }

    const initialState = resolveInitialSortState(this._configuration, this._capabilities, filter);
    this._field = initialState.field;
    this._direction = initialState.direction;

    if (initialState.shouldApply) {
      applyCollectionSort(this.#collectionContext, initialState, this._capabilities);
      persistSortState(this._configuration, initialState, this._capabilities);
    }

    this._ready = true;
    this.#initializedForContext = true;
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

  #isFieldEnabled(field: MediaSortField): boolean {
    return canSortByField(field, this._capabilities);
  }

  override render() {
    if (!this._ready || !this._configuration) {
      return html``;
    }

    const fieldLabel = getSortOptionLabel(this._field);
    const directionLabel = this._direction === "asc" ? "Sort ascending" : "Sort descending";
    const directionSymbol = this._direction === "asc" ? "↑" : "↓";
    const fieldButtonLabel = `Sort media by ${fieldLabel}`;

    return html`
      <div class="sort-control" role="group" aria-label="Media sort options">
        <uui-button
          id="umbfy-media-order-field"
          look="outline"
          color="default"
          label=${fieldButtonLabel}
          title=${fieldButtonLabel}
          popovertarget="umbfy-media-order-field-popover"
        >
          ${fieldLabel}
          <uui-symbol-expand .open=${this._popoverOpen}></uui-symbol-expand>
        </uui-button>
        <uui-popover-container
          id="umbfy-media-order-field-popover"
          placement="bottom-start"
          @toggle=${this.#onPopoverToggle}
        >
          <umb-popover-layout>
            ${this._configuration.sortOptions.map((option) => {
              const enabled = this.#isFieldEnabled(option.field);
              return html`
                <uui-menu-item
                  label=${option.label}
                  ?active=${option.field === this._field}
                  ?disabled=${!enabled}
                  title=${enabled
                    ? option.label
                    : `${option.label} is unavailable for the current Media collection configuration`}
                  @click-label=${() => this.#selectField(option.field)}
                ></uui-menu-item>
              `;
            })}
          </umb-popover-layout>
        </uui-popover-container>
        <uui-button
          look="outline"
          color="default"
          label=${directionLabel}
          title=${directionLabel}
          ?disabled=${!this.#isFieldEnabled(this._field)}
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
      flex-shrink: 0;
    }
  `;
}

export default UmbFyMediaOrderSortElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-sort": UmbFyMediaOrderSortElement;
  }
}
