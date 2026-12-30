import { UmbPickerModalBaseElement } from "@umbraco-cms/backoffice/picker";
import { UmbPickerContext } from "@umbraco-cms/backoffice/picker";
import {
  UMB_MEDIA_COLLECTION_REPOSITORY_ALIAS,
  UMB_MEDIA_ENTITY_TYPE,
  UMB_MEDIA_ROOT_ENTITY_TYPE,
  UmbMediaItemRepository,
  UmbMediaSearchProvider,
  UmbMediaTreeRepository,
} from "@umbraco-cms/backoffice/media";
import { UmbFileDropzoneItemStatus } from "@umbraco-cms/backoffice/dropzone";
import { UmbMediaTypeStructureRepository } from "@umbraco-cms/backoffice/media-type";
import { createExtensionApiByAlias } from "@umbraco-cms/backoffice/extension-registry";
import { debounce, UmbPaginationManager } from "@umbraco-cms/backoffice/utils";
import { observeMultiple } from "@umbraco-cms/backoffice/observable-api";
import { UMB_CURRENT_USER_CONTEXT, type UmbCurrentUserContext } from "@umbraco-cms/backoffice/current-user";
import { UMB_PROPERTY_TYPE_BASED_PROPERTY_CONTEXT } from "@umbraco-cms/backoffice/content";
import { UMB_VARIANT_CONTEXT } from "@umbraco-cms/backoffice/variant";
import {
  css,
  customElement,
  html,
  ifDefined,
  nothing,
  query,
  repeat,
  state,
} from "@umbraco-cms/backoffice/external/lit";
import { loadMediaOrderConfiguration } from "../compatibility/configuration.js";
import { getSortOptionLabel } from "../sorting/media-sort.defaults.js";
import {
  createDefaultCapabilities,
  createNewestFirstSortState,
  createSortState,
  persistSortState,
  resolveInitialSortState,
  toggleSortDirection,
} from "../sorting/media-sort.service.js";
import type {
  MediaOrderConfiguration,
  MediaSortDirection,
  MediaSortField,
} from "../sorting/media-sort.model.js";
import { formatMediaBytes } from "../utils/format-media-bytes.js";
import {
  isInsideStartNodes,
  markNoAccess,
  mediaPickerStartCandidates,
  trimToStartNode,
} from "./media-picker-start-location.js";

type PickerEntity = {
  name: string;
  unique: string | null;
  entityType: string;
  mediaType?: { unique?: string };
  /** Above the user's start nodes: shown greyed out, as in the content tree. */
  noAccess?: boolean;
};

type PickerItem = {
  unique: string;
  name: string;
  entityType: string;
  hasChildren: boolean;
  /** Shown only as the way to one of the user's start nodes; it can be opened but not picked. */
  noAccess?: boolean;
  createDate?: Date | string;
  mediaType: { unique: string; icon?: string; alias?: string };
  values?: Array<{ alias?: string; value?: unknown }>;
};

type CollectionRepository = {
  requestCollection(query: Record<string, unknown>): Promise<{
    data?: { items: Array<Record<string, unknown>>; total: number };
    error?: unknown;
  }>;
  destroy(): void;
};

const mediaRoot: PickerEntity = {
  name: "Media",
  unique: null,
  entityType: UMB_MEDIA_ROOT_ENTITY_TYPE,
};

@customElement("umbfy-media-order-media-picker-modal")
export class UmbfyMediaOrderMediaPickerModalElement extends UmbPickerModalBaseElement {
  #mediaTreeRepository = new UmbMediaTreeRepository(this);
  #mediaItemRepository = new UmbMediaItemRepository(this);
  #mediaSearchProvider = new UmbMediaSearchProvider(this);
  #mediaTypeStructureRepository = new UmbMediaTypeStructureRepository(this);
  #collectionRepository?: CollectionRepository;
  #folderTypeUniques = new Set<string>();
  #hasMediaRootAccess = false;
  #mediaStartNodeUniques: string[] = [];
  #resolveMediaAccess?: () => void;
  #mediaAccessReady = new Promise<void>((resolve) => {
    this.#resolveMediaAccess = resolve;
  });
  #dataType?: { unique?: string };
  #pagingMap = new Map<string, UmbPaginationManager>();
  #contextCulture?: string;
  #locationMemoryUnique = "UmbMediaItemPickerLocation";
  #viewMemoryUnique = "UmbMediaItemPickerView";
  #sortReady = false;

  protected override _pickerContext = new UmbPickerContext(this);

  @state() private _selectableFilter: (item: PickerItem) => boolean = () => true;
  @state() private _currentChildren: PickerItem[] = [];
  @state() private _currentPage = 1;
  @state() private _currentTotalPages = 0;
  @state() private _searchResult: PickerItem[] = [];
  @state() private _searchFrom?: { unique: string | null; entityType: string };
  @state() private _searchQuery = "";
  @state() private _currentMediaEntity: PickerEntity = mediaRoot;
  @state() private _isSelectionMode = false;
  @state() private _startNode?: {
    unique: string;
    name: string;
    entityType: string;
    mediaType?: { unique?: string };
  };
  @state() private _noAccess = false;
  @state() private _searching = false;
  @state() private _currentView: "cards" | "table" = "cards";
  @state() private _field: MediaSortField = "createDate";
  @state() private _direction: MediaSortDirection = "desc";
  @state() private _configuration?: MediaOrderConfiguration;
  @state() private _popoverOpen = false;
  @state() private _ancestors: PickerEntity[] = [mediaRoot];

  @query("#dropzone")
  private _dropzone?: HTMLElement & { browse(): void };

  constructor() {
    super();

    void loadMediaOrderConfiguration().then((configuration) => {
      this._configuration = configuration;
      this.#initSort();
    });

    this.consumeContext(UMB_PROPERTY_TYPE_BASED_PROPERTY_CONTEXT, (context) => {
      this.observe(context?.dataType, (dataType) => {
        this.#dataType = dataType as { unique?: string } | undefined;
      });
    });

    this.consumeContext(UMB_VARIANT_CONTEXT, (context) => {
      this.observe(context?.culture, (culture) => {
        this.#contextCulture = culture ?? undefined;
      });
    });

    this.consumeContext(UMB_CURRENT_USER_CONTEXT, (context) => {
      const currentUser = context as UmbCurrentUserContext | undefined;
      if (!currentUser) {
        return;
      }

      this.observe(
        observeMultiple([currentUser.hasMediaRootAccess, currentUser.mediaStartNodeUniques]),
        ([hasMediaRootAccess, mediaStartNodeUniques]) => {
          // These observables emit undefined before the current-user request completes.
          if (typeof hasMediaRootAccess !== "boolean" || !Array.isArray(mediaStartNodeUniques)) {
            return;
          }
          this.#hasMediaRootAccess = hasMediaRootAccess;
          this.#mediaStartNodeUniques =
            (mediaStartNodeUniques as Array<{ unique: string }>).map((item) => item.unique);
          this.#resolveMediaAccess?.();
          this.#resolveMediaAccess = undefined;
          void this.#checkMediaAccess();
        },
        "umbfyPickerUserMediaAccess",
      );
    });
  }

  override async connectedCallback() {
    super.connectedCallback();
    const pickableFilter = (this.data as { pickableFilter?: (item: PickerItem) => boolean } | undefined)?.pickableFilter;
    if (pickableFilter) {
      this._selectableFilter = pickableFilter;
    }
  }

  override updated(changed: Map<PropertyKey, unknown>) {
    super.updated(changed);
    if (changed.has("_currentMediaEntity")) {
      void this.#checkMediaAccess();
    }
  }

  override async firstUpdated(changed: Map<PropertyKey, unknown>) {
    super.firstUpdated(changed);

    // The user's start nodes may arrive after the modal's first render. Wait for them
    // before loading a collection, otherwise restricted users query the Media root.
    if (await this.getContext(UMB_CURRENT_USER_CONTEXT).catch(() => undefined)) {
      await this.#mediaAccessReady;
    }

    await this.#openStartLocation();

    const rememberedView = this.#getViewFromMemory();
    if (rememberedView === "cards" || rememberedView === "table") {
      this._currentView = rememberedView;
    }

    await this.#loadFolderTypes();
    this.#initSort();
    await this.#loadChildren();
    await this.#refreshAncestors();
  }

  #initSort() {
    if (!this._configuration || this.#sortReady) {
      return;
    }

    const capabilities = createDefaultCapabilities(["umbracoBytes"]);
    const initial = resolveInitialSortState(this._configuration, capabilities);
    this._field = initial.field;
    this._direction = initial.direction;
    this.#sortReady = true;
    persistSortState(this._configuration, initial, capabilities);
  }

  async #openStartLocation() {
    const configured = (this.data as { startNode?: { unique?: string } } | undefined)?.startNode?.unique;
    const candidates = mediaPickerStartCandidates({
      configured,
      remembered: this.#getLocationFromMemory()?.entity.unique,
      hasMediaRootAccess: this.#hasMediaRootAccess,
      startNodes: this.#mediaStartNodeUniques,
    });
    if (!candidates.length) {
      return;
    }

    const { data } = await this.#mediaItemRepository.requestItems([...new Set(candidates.map((c) => c.unique))]);
    const items = (data ?? []) as Array<{
      unique: string;
      name: string;
      entityType: string;
      mediaType?: { unique?: string };
    }>;
    this._startNode = items.find((item) => item.unique === configured);

    for (const candidate of candidates) {
      const item = items.find((i) => i.unique === candidate.unique);
      if (!item || (candidate.checkAccess && !(await this.#isInsideStartNodes(item)))) {
        continue;
      }
      this._currentMediaEntity = {
        name: item.name,
        unique: item.unique,
        entityType: item.entityType,
        mediaType: { unique: item.mediaType?.unique },
      };
      this._searchFrom = { unique: item.unique, entityType: item.entityType };
      return;
    }
  }

  /** True when the user may use this folder: it is one of their start nodes or below one. */
  async #isInsideStartNodes(entity: { unique: string | null; entityType: string }): Promise<boolean> {
    const { unique, entityType } = entity;
    const isInside = (ancestors: string[]) =>
      isInsideStartNodes(unique, ancestors, this.#hasMediaRootAccess, this.#mediaStartNodeUniques);
    if (unique === null || isInside([]) || !this.#mediaStartNodeUniques.length) {
      return isInside([]);
    }

    const { data } = await this.#mediaTreeRepository.requestTreeItemAncestors({ treeItem: { unique, entityType } });
    return isInside(((data as Array<{ unique: string }> | undefined) ?? []).map((item) => item.unique));
  }

  async #checkMediaAccess() {
    const entity = this._currentMediaEntity;
    const inside = await this.#isInsideStartNodes(entity);
    if (this._currentMediaEntity === entity) {
      this._noAccess = !inside;
    }
  }

  async #loadFolderTypes() {
    const folderTypes = await this.#mediaTypeStructureRepository.requestMediaTypesOfFolders();
    this.#folderTypeUniques = new Set(
      (folderTypes as Array<{ unique?: string }>).map((type) => type.unique).filter((id): id is string => Boolean(id)),
    );
  }

  async #ensureCollectionRepository() {
    if (!this.#collectionRepository) {
      this.#collectionRepository = await createExtensionApiByAlias<CollectionRepository>(
        this,
        UMB_MEDIA_COLLECTION_REPOSITORY_ALIAS,
      );
    }
    return this.#collectionRepository;
  }

  async #loadChildren() {
    const entity = this._currentMediaEntity;
    const key = `${entity.entityType}:${entity.unique}`;
    let pagination = this.#pagingMap.get(key);
    if (!pagination) {
      pagination = new UmbPaginationManager();
      pagination.setPageSize(100);
      this.#pagingMap.set(key, pagination);
    }
    const paging = { skip: pagination.getSkip(), take: pagination.getPageSize() };

    // The collection API refuses anything outside the user's start nodes, including the Media root. There the tree API
    // decides what is listed, exactly as in the native picker: the way to the start nodes, or everything when the
    // property's data type ignores user start nodes.
    const page = (await this.#isInsideStartNodes(entity))
      ? await this.#requestCollectionPage(entity, paging)
      : await this.#requestTreePage(entity, paging);
    if (this._currentMediaEntity !== entity) {
      return; // Navigated on while this was loading.
    }

    this._currentChildren = page.items;
    pagination.setTotalItems(page.total);
    this._currentPage = pagination.getCurrentPageNumber();
    this._currentTotalPages = pagination.getTotalPages();
  }

  async #requestCollectionPage(entity: PickerEntity, paging: { skip: number; take: number }) {
    const repository = await this.#ensureCollectionRepository();
    // Do not pass the Media Picker property data type as dataTypeId — that id is not a
    // List View. Native collection APIs then fail (empty grid) when sorting by name.
    const { data, error } = await repository.requestCollection({
      unique: entity.unique ?? undefined,
      orderBy: this._field,
      orderDirection: this._direction,
      ...paging,
    });
    if (error || !data) {
      console.error("[UMBFY.MediaOrder] Media picker collection request failed", error);
      return { items: [], total: 0 };
    }
    return { items: data.items.map((item) => this.#mapCollectionItem(item)), total: data.total ?? 0 };
  }

  /** The tree has its own order and no file sizes, so each page is sorted here by name or date. */
  async #requestTreePage(entity: PickerEntity, paging: { skip: number; take: number }) {
    const { data, error } = await this.#mediaTreeRepository.requestTreeItemsOf({
      parent: { unique: entity.unique, entityType: entity.entityType },
      dataType: this.#dataType?.unique ? { unique: this.#dataType.unique } : undefined,
      ...paging,
    } as Parameters<UmbMediaTreeRepository["requestTreeItemsOf"]>[0]);
    if (error || !data) {
      console.error("[UMBFY.MediaOrder] Media picker tree request failed", error);
      return { items: [], total: 0 };
    }
    const items = data.items.map((item) => ({
      ...this.#mapSearchItem(item as unknown as Record<string, unknown>),
      noAccess: item.noAccess,
    }));
    return { items: this.#sortClient(items), total: data.total ?? 0 };
  }

  #isSelectable(item: PickerItem) {
    return !item.noAccess && this._selectableFilter(item);
  }

  #mapCollectionItem(item: Record<string, unknown>): PickerItem {
    const mediaType = (item.mediaType as { unique?: string; icon?: string; alias?: string } | undefined) ?? {};
    const alias = String(mediaType.alias ?? item.contentTypeAlias ?? "");
    const isFolder =
      this.#folderTypeUniques.has(String(mediaType.unique ?? "")) ||
      alias.toLowerCase() === "folder" ||
      String(mediaType.icon ?? "").includes("folder");

    return {
      unique: String(item.unique ?? ""),
      name: String(item.name ?? ""),
      entityType: String(item.entityType ?? UMB_MEDIA_ENTITY_TYPE),
      hasChildren: isFolder,
      createDate: item.createDate as Date | string | undefined,
      mediaType: {
        unique: String(mediaType.unique ?? ""),
        icon: mediaType.icon,
        alias,
      },
      values: item.values as Array<{ alias?: string; value?: unknown }> | undefined,
    };
  }

  #mapSearchItem(item: Record<string, unknown>): PickerItem {
    const mediaType = (item.mediaType as { unique?: string; icon?: string; alias?: string } | undefined) ?? {};
    const alias = String(mediaType.alias ?? "");
    const isFolder =
      this.#folderTypeUniques.has(String(mediaType.unique ?? "")) ||
      Boolean(item.hasChildren) ||
      alias.toLowerCase() === "folder";

    return {
      unique: String(item.unique ?? item.id ?? ""),
      name: String(item.name ?? ""),
      entityType: String(item.entityType ?? UMB_MEDIA_ENTITY_TYPE),
      hasChildren: isFolder,
      createDate: item.createDate as Date | string | undefined,
      mediaType: {
        unique: String(mediaType.unique ?? ""),
        icon: mediaType.icon,
        alias,
      },
      values: item.values as Array<{ alias?: string; value?: unknown }> | undefined,
    };
  }

  async #onDropzoneChange(event: Event) {
    const uploaded = (event.target as { value?: Array<{ unique: string; status: string }> }).value ?? [];
    const completed = uploaded.filter((item) => item.status === UmbFileDropzoneItemStatus.COMPLETE);
    if (!completed.length) {
      return;
    }

    this.#applySort(createNewestFirstSortState());
    await this.#reloadFirstPage();

    const uniques = completed.map((item) => item.unique);
    const multiple = Boolean((this.data as { multiple?: boolean } | undefined)?.multiple);
    if (multiple) {
      const existing = (this.value as { selection?: string[] } | undefined)?.selection ?? [];
      const selection = [...new Set([...existing, ...uniques])];
      this._isSelectionMode = selection.length > 0;
      this.modalContext?.setValue({ selection });
    } else {
      this._isSelectionMode = true;
      this.modalContext?.setValue({ selection: [uniques[0]] });
    }
  }

  async #reloadFirstPage() {
    const key = `${this._currentMediaEntity.entityType}:${this._currentMediaEntity.unique}`;
    this.#pagingMap.get(key)?.setCurrentPageNumber(1);
    await this.#loadChildren();
  }

  #onViewSelect(view: "cards" | "table") {
    this._currentView = view;
    this.#setViewInMemory(view);
  }

  #onOpen(item: PickerItem) {
    this.#clearSearch();
    this._currentMediaEntity = {
      name: item.name,
      unique: item.unique,
      entityType: item.entityType,
      mediaType: { unique: item.mediaType.unique },
    };
    this._searchFrom = { unique: item.unique, entityType: item.entityType };
    this.#setLocationInMemory();
    void this.#loadChildren().then(() => this.#refreshAncestors());
  }

  #onSelected(unique: string) {
    const multiple = Boolean((this.data as { multiple?: boolean } | undefined)?.multiple);
    const current = (this.value as { selection?: string[] } | undefined)?.selection ?? [];
    const selection = multiple ? [...current, unique] : [unique];
    this._isSelectionMode = selection.length > 0;
    this.modalContext?.setValue({ selection });
  }

  #onDeselected(unique: string) {
    const current = (this.value as { selection?: string[] } | undefined)?.selection ?? [];
    const selection = current.filter((value) => value !== unique);
    this._isSelectionMode = selection.length > 0;
    this.modalContext?.setValue({ selection });
  }

  #clearSearch() {
    this._searchQuery = "";
    this._searchResult = [];
  }

  async #searchMedia() {
    if (!this._searchQuery) {
      this.#clearSearch();
      this._searching = false;
      return;
    }

    const extra = (this.data as { search?: { queryParams?: Record<string, unknown> } } | undefined)?.search?.queryParams;
    const { data } = await this.#mediaSearchProvider.search({
      query: this._searchQuery,
      includeTrashed: false,
      searchFrom: this._searchFrom,
      culture: this.#contextCulture,
      dataTypeUnique: this.#dataType?.unique,
      ...extra,
    });

    const items = ((data as { items?: Array<Record<string, unknown>> } | undefined)?.items ?? []).map((item) =>
      this.#mapSearchItem(item),
    );
    this._searchResult = this.#sortClient(items);
    this._searching = false;
  }

  #debouncedSearch = debounce(() => {
    void this.#searchMedia();
  }, 500);

  #onSearch(event: Event) {
    this._searchQuery = (event.target as HTMLInputElement).value.toLocaleLowerCase();
    this._searching = true;
    this.#debouncedSearch();
  }

  #sortClient(items: PickerItem[]): PickerItem[] {
    const factor = this._direction === "asc" ? 1 : -1;
    return [...items].sort((left, right) => {
      if (this._field === "name") {
        return left.name.localeCompare(right.name) * factor;
      }

      if (this._field === "createDate") {
        const leftTime = left.createDate ? new Date(left.createDate).getTime() : 0;
        const rightTime = right.createDate ? new Date(right.createDate).getTime() : 0;
        return (leftTime - rightTime) * factor;
      }

      return (this.#rawBytes(left) - this.#rawBytes(right)) * factor;
    });
  }

  #rawBytes(item: PickerItem): number {
    const parsed = Number(item.values?.find((value) => value.alias === "umbracoBytes")?.value);
    return Number.isFinite(parsed) ? parsed : -1;
  }

  async #refreshAncestors() {
    if (!this._currentMediaEntity.unique) {
      this._ancestors = [mediaRoot];
      return;
    }

    const { data } = await this.#mediaTreeRepository.requestTreeItemAncestors({
      treeItem: {
        unique: this._currentMediaEntity.unique,
        entityType: this._currentMediaEntity.entityType,
      },
    });

    const ancestors = ((data as Array<{ unique: string; name: string; entityType: string }> | undefined) ?? []).map(
      (item) => ({
        unique: item.unique,
        name: item.name,
        entityType: item.entityType,
      }),
    );

    const path = [
      mediaRoot,
      ...ancestors.filter((item) => item.unique !== this._currentMediaEntity.unique),
      {
        unique: this._currentMediaEntity.unique,
        name: this._currentMediaEntity.name,
        entityType: this._currentMediaEntity.entityType,
      },
    ];
    this._ancestors = trimToStartNode(
      markNoAccess(path, this.#hasMediaRootAccess, this.#mediaStartNodeUniques),
      this._startNode?.unique,
    );
  }

  #onBreadcrumbClick(entity: PickerEntity) {
    this.#clearSearch();
    this._currentMediaEntity = entity;
    this._searchFrom = entity.unique ? { unique: entity.unique, entityType: entity.entityType } : undefined;
    this.#setLocationInMemory();
    void this.#loadChildren().then(() => this.#refreshAncestors());
  }

  #onPageChange(event: Event) {
    event.stopPropagation();
    const key = `${this._currentMediaEntity.entityType}:${this._currentMediaEntity.unique}`;
    const pagination = this.#pagingMap.get(key);
    if (!pagination) {
      return;
    }
    pagination.setCurrentPageNumber((event.target as unknown as { current: number }).current);
    void this.#loadChildren();
  }

  #canNavigate(item: PickerItem) {
    return this.#folderTypeUniques.has(item.mediaType.unique) || item.hasChildren;
  }

  #onSearchFromChange(event: Event) {
    this._searchFrom = (event.target as HTMLInputElement).checked
      ? { unique: this._currentMediaEntity.unique, entityType: this._currentMediaEntity.entityType }
      : undefined;
  }

  #setLocationInMemory() {
    this._pickerContext.interactionMemory.setMemory({
      unique: this.#locationMemoryUnique,
      value: {
        location: {
          entity: {
            entityType: this._currentMediaEntity.entityType,
            unique: this._currentMediaEntity.unique,
          },
        },
      },
    });
  }

  #getLocationFromMemory() {
    const memory = this._pickerContext.interactionMemory.getMemory(this.#locationMemoryUnique) as
      | { value?: { location?: { entity: { unique?: string; entityType: string } } } }
      | undefined;
    return memory?.value?.location;
  }

  #setViewInMemory(view: "cards" | "table") {
    this._pickerContext.interactionMemory.setMemory({
      unique: this.#viewMemoryUnique,
      value: { view },
    });
  }

  #getViewFromMemory() {
    const memory = this._pickerContext.interactionMemory.getMemory(this.#viewMemoryUnique) as
      | { value?: { view?: "cards" | "table" } }
      | undefined;
    return memory?.value?.view;
  }

  #applySort(state: { field: MediaSortField; direction: MediaSortDirection }) {
    this._field = state.field;
    this._direction = state.direction;
    if (this._configuration) {
      persistSortState(this._configuration, state, createDefaultCapabilities(["umbracoBytes"]));
    }
  }

  #selectField(field: MediaSortField) {
    this.#applySort(createSortState(field));
    this._popoverOpen = false;
    void this.#reloadFirstPage();
    if (this._searchQuery) {
      this._searchResult = this.#sortClient(this._searchResult);
    }
  }

  #toggleDirection() {
    this.#applySort(createSortState(this._field, toggleSortDirection(this._direction)));
    void this.#reloadFirstPage();
    if (this._searchQuery) {
      this._searchResult = this.#sortClient(this._searchResult);
    }
  }

  #size(item: PickerItem): string {
    if (this.#canNavigate(item)) {
      return "";
    }
    const formatted = formatMediaBytes(item.values?.find((value) => value.alias === "umbracoBytes")?.value);
    return formatted === "—" ? "" : formatted;
  }

  override render() {
    return html`
      <umb-body-layout headline=${this.localize.term("defaultdialogs_chooseMedia")}>
        ${this.#renderBody()} ${this.#renderBreadcrumb()}
        <div slot="actions">
          <uui-button label=${this.localize.term("general_close")} @click=${this._rejectModal}></uui-button>
          <uui-button
            label=${this.localize.term("general_choose")}
            look="primary"
            color="positive"
            @click=${this._submitModal}
          ></uui-button>
        </div>
      </umb-body-layout>
    `;
  }

  #renderBody() {
    return html`
      ${this.#renderToolbar()}
      <umb-dropzone-media
        id="dropzone"
        multiple
        @change=${this.#onDropzoneChange}
        .parentUnique=${this._currentMediaEntity.unique}
        .noAccess=${this._noAccess}
      ></umb-dropzone-media>
      ${this._searchQuery ? this.#renderSearchResult() : this.#renderCurrentChildren()}
    `;
  }

  #renderSearchResult() {
    if (!this._searchResult.length && !this._searching) {
      return html`<div class="container"><p>${this.localize.term("content_listViewNoItems")}</p></div>`;
    }

    return this._currentView === "table"
      ? this.#renderTable(this._searchResult)
      : html`<div id="media-grid">
          ${repeat(
            this._searchResult,
            (item) => item.unique,
            (item) => this.#renderCard(item),
          )}
        </div>`;
  }

  #renderCurrentChildren() {
    if (!this._currentChildren.length) {
      return html`<div class="container"><p>${this.localize.term("content_listViewNoItems")}</p></div>`;
    }

    return html`
      ${this._currentView === "table"
        ? this.#renderTable(this._currentChildren)
        : html`<div id="media-grid">
            ${repeat(
              this._currentChildren,
              (item) => item.unique,
              (item) => this.#renderCard(item),
            )}
          </div>`}
      ${this._currentTotalPages > 1
        ? html`<uui-pagination
            .current=${this._currentPage}
            .total=${this._currentTotalPages}
            firstlabel=${this.localize.term("general_first")}
            previouslabel=${this.localize.term("general_previous")}
            nextlabel=${this.localize.term("general_next")}
            lastlabel=${this.localize.term("general_last")}
            @change=${this.#onPageChange}
          ></uui-pagination>`
        : nothing}
    `;
  }

  #renderToolbar() {
    const fieldLabel = getSortOptionLabel(this._field);
    const directionLabel = this._direction === "asc" ? "Sort ascending" : "Sort descending";

    return html`
      <div id="toolbar">
        <div id="search">
          <uui-input
            name="media-search"
            label=${this.localize.term("general_search")}
            placeholder=${this.localize.term("placeholders_search")}
            @input=${this.#onSearch}
            value=${this._searchQuery}
          >
            <div slot="prepend">
              ${this._searching
                ? html`<uui-loader-circle id="searching-indicator"></uui-loader-circle>`
                : html`<uui-icon name="search"></uui-icon>`}
            </div>
          </uui-input>
          ${this._currentMediaEntity.unique && this._currentMediaEntity.unique !== this._startNode?.unique
            ? html`<uui-checkbox
                ?checked=${this._searchFrom?.unique === this._currentMediaEntity.unique}
                @change=${this.#onSearchFromChange}
                label=${`Search only in ${this._currentMediaEntity.name}`}
              ></uui-checkbox>`
            : nothing}
        </div>

        <uui-button
          look="outline"
          color="default"
          label="Sort media by"
          aria-label="Sort media by"
          popovertarget="umbfy-picker-sort-popover"
        >
          Sort: ${fieldLabel}
          <uui-symbol-expand .open=${this._popoverOpen}></uui-symbol-expand>
        </uui-button>
        <uui-popover-container
          id="umbfy-picker-sort-popover"
          placement="bottom-start"
          @toggle=${(event: ToggleEvent) => {
            this._popoverOpen = event.newState === "open";
          }}
        >
          <umb-popover-layout>
            ${(this._configuration?.sortOptions ?? []).map(
              (option) => html`
                <uui-menu-item
                  label=${option.label}
                  ?active=${option.field === this._field}
                  @click-label=${() => this.#selectField(option.field)}
                ></uui-menu-item>
              `,
            )}
          </umb-popover-layout>
        </uui-popover-container>
        <uui-button
          look="outline"
          color="default"
          label=${directionLabel}
          aria-label=${directionLabel}
          @click=${this.#toggleDirection}
        >
          ${this._direction === "asc" ? "↑" : "↓"}
        </uui-button>

        <uui-button
          @click=${() => this._dropzone?.browse()}
          label=${this.localize.term("general_upload")}
          look="outline"
          color="default"
          .disabled=${this._noAccess}
        ></uui-button>
        <uui-button compact popovertarget="media-picker-view-popover" label="View">
          <umb-icon name=${this._currentView === "cards" ? "icon-grid" : "icon-table"}></umb-icon>
        </uui-button>
        <uui-popover-container id="media-picker-view-popover" placement="bottom-end">
          <umb-popover-layout>
            <div id="view-dropdown">
              <uui-menu-item
                label=${this.localize.term("collection_cardViewLabel")}
                @click-label=${() => this.#onViewSelect("cards")}
                ?active=${this._currentView === "cards"}
              >
                <umb-icon slot="icon" name="icon-grid"></umb-icon>
              </uui-menu-item>
              <uui-menu-item
                label=${this.localize.term("collection_tableViewLabel")}
                @click-label=${() => this.#onViewSelect("table")}
                ?active=${this._currentView === "table"}
              >
                <umb-icon slot="icon" name="icon-table"></umb-icon>
              </uui-menu-item>
            </div>
          </umb-popover-layout>
        </uui-popover-container>
      </div>
    `;
  }

  #renderCard(item: PickerItem) {
    const canNavigate = this.#canNavigate(item);
    const selectable = this.#isSelectable(item);
    const disabled = !(selectable || canNavigate);
    const size = this.#size(item);
    const selection = (this.value as { selection?: string[] } | undefined)?.selection ?? [];

    return html`
      <div class="card-wrap">
        <uui-card-media
          class=${ifDefined(disabled ? "not-allowed" : item.noAccess ? "no-access" : undefined)}
          title=${item.name}
          .name=${item.name}
          data-mark="${item.entityType}:${item.unique}"
          @open=${() => this.#onOpen(item)}
          @selected=${() => this.#onSelected(item.unique)}
          @deselected=${() => this.#onDeselected(item.unique)}
          ?selected=${selection.includes(item.unique)}
          ?selectable=${selectable}
          ?select-only=${this._isSelectionMode || canNavigate === false}
        >
          <umb-media-thumbnail
            unique=${item.unique}
            alt=${item.name}
            icon=${item.mediaType.icon ?? ""}
          ></umb-media-thumbnail>
        </uui-card-media>
        ${size ? html`<span class="size-badge" title=${`File size ${size}`}>${size}</span>` : nothing}
      </div>
    `;
  }

  #renderTable(items: PickerItem[]) {
    const tableItems = items.map((item) => {
      const canNavigate = this.#canNavigate(item);
      const selectable = this.#isSelectable(item);
      const selectableInTable = this._isSelectionMode ? selectable : !canNavigate && selectable;
      const size = this.#size(item);

      return {
        id: item.unique,
        icon: item.mediaType.icon,
        selectable: selectableInTable,
        data: [
          {
            columnAlias: "name",
            value:
              canNavigate && !this._isSelectionMode
                ? html`<uui-button
                    look="default"
                    compact
                    class=${ifDefined(item.noAccess ? "no-access" : undefined)}
                    label=${item.name}
                    @click=${(event: Event) => {
                      event.stopPropagation();
                      this.#onOpen(item);
                    }}
                    >${item.name}</uui-button
                  >`
                : html`<span class="table-name">${item.name}</span>`,
          },
          {
            columnAlias: "createDate",
            value: item.createDate ? this.localize.dateTime(item.createDate) : "",
          },
          {
            columnAlias: "umbracoBytes",
            value: size || "—",
          },
        ],
      };
    });

    return html`
      <umb-table
        .config=${{ allowSelection: true }}
        .columns=${[
          { name: this.localize.term("general_name"), alias: "name" },
          { name: this.localize.term("content_createDate"), alias: "createDate" },
          { name: "Size", alias: "umbracoBytes" },
        ]}
        .items=${tableItems}
        .selection=${(this.value as { selection?: string[] } | undefined)?.selection ?? []}
        @selected=${(event: Event & { getItemId?: () => string | undefined }) => {
          const id = event.getItemId?.();
          if (id) this.#onSelected(id);
        }}
        @deselected=${(event: Event & { getItemId?: () => string | undefined }) => {
          const id = event.getItemId?.();
          if (id) this.#onDeselected(id);
        }}
      ></umb-table>
    `;
  }

  #renderBreadcrumb() {
    if (this._searchQuery && this._currentMediaEntity.unique && !this._searchFrom) {
      return nothing;
    }

    return html`
      <div slot="footer-info" class="breadcrumb">
        ${this._ancestors.map(
          (entity, index) => html`
            ${index > 0 ? html`<span class="sep">/</span>` : nothing}
            <uui-button
              compact
              look="default"
              class=${ifDefined(entity.noAccess ? "no-access" : undefined)}
              label=${entity.name}
              ?disabled=${index === this._ancestors.length - 1}
              @click=${() => this.#onBreadcrumbClick(entity)}
            ></uui-button>
          `,
        )}
      </div>
    `;
  }

  static override styles = [
    css`
      #toolbar {
        display: flex;
        gap: var(--uui-size-3);
        align-items: flex-start;
        margin-bottom: var(--uui-size-3);
        flex-wrap: wrap;
      }
      #search {
        flex: 1 1 16rem;
        min-width: 12rem;
      }
      #search uui-input {
        width: 100%;
        margin-bottom: var(--uui-size-3);
      }
      #search uui-input [slot="prepend"] {
        display: flex;
        align-items: center;
      }
      #media-grid {
        display: grid;
        gap: var(--uui-size-space-5);
        grid-template-columns: repeat(auto-fill, minmax(var(--umb-card-medium-min-width), 1fr));
        grid-auto-rows: var(--umb-card-medium-min-width);
      }
      .card-wrap {
        position: relative;
        min-height: 0;
        height: 100%;
      }
      .card-wrap uui-card-media {
        height: 100%;
      }
      .size-badge {
        position: absolute;
        top: var(--uui-size-space-3);
        left: 50%;
        transform: translateX(-50%);
        z-index: 3;
        max-width: calc(100% - 5.5rem);
        padding: 0.2rem 0.45rem;
        border-radius: var(--uui-border-radius);
        background: rgba(0, 0, 0, 0.65);
        color: #fff;
        font-size: 11px;
        font-weight: 600;
        line-height: 1.2;
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
        pointer-events: none;
      }
      .not-allowed {
        cursor: not-allowed;
        opacity: 0.5;
      }
      .no-access {
        opacity: 0.6;
      }
      uui-pagination {
        margin-top: var(--uui-size-layout-1);
      }
      .table-name {
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
      }
      #view-dropdown {
        padding: var(--uui-size-space-3);
        --uui-menu-item-flat-structure: 1;
      }
      .breadcrumb {
        display: flex;
        align-items: center;
        gap: var(--uui-size-space-1);
        min-width: 0;
        flex-wrap: wrap;
      }
      .breadcrumb .sep {
        opacity: 0.5;
      }
    `,
  ];
}

export default UmbfyMediaOrderMediaPickerModalElement;
export { UmbfyMediaOrderMediaPickerModalElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-media-picker-modal": UmbfyMediaOrderMediaPickerModalElement;
  }
}
