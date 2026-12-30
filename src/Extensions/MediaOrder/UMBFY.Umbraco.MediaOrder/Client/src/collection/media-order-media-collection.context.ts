import {
  UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN,
  UMB_MEDIA_PLACEHOLDER_ENTITY_TYPE,
  UMB_MEDIA_GRID_COLLECTION_VIEW_ALIAS,
  type UmbMediaCollectionFilterModel,
  type UmbMediaCollectionItemModel,
} from "@umbraco-cms/backoffice/media";
import { UmbDefaultCollectionContext } from "@umbraco-cms/backoffice/collection";
import { UmbArrayState } from "@umbraco-cms/backoffice/observable-api";
import { UmbDeprecation } from "@umbraco-cms/backoffice/utils";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";

export class UmbfyMediaOrderMediaCollectionContext extends UmbDefaultCollectionContext<
  UmbMediaCollectionItemModel,
  UmbMediaCollectionFilterModel
> {
  #placeholders = new UmbArrayState<UmbMediaCollectionItemModel>([], (item) => item.unique);

  readonly placeholders = this.#placeholders.asObservable();

  constructor(host: UmbControllerHost) {
    super(host, UMB_MEDIA_GRID_COLLECTION_VIEW_ALIAS);
  }

  setPlaceholders(
    partial: Array<{
      unique: string;
      status: string;
      name?: string;
    }>,
  ) {
    const items = this._items.getValue();
    const date = new Date();
    const placeholders = partial
      .filter((placeholder) => !items.find((item) => item.unique === placeholder.unique))
      .map((placeholder) => ({
        updateDate: date,
        createDate: date,
        entityType: UMB_MEDIA_PLACEHOLDER_ENTITY_TYPE,
        flags: [],
        ...placeholder,
      }))
      .reverse() as UmbMediaCollectionItemModel[];

    this.#placeholders.setValue(placeholders);
    this._items.setValue([...placeholders, ...items]);
    this._totalItems.setValue(placeholders.length + items.length);
    this.pagination.setTotalItems(placeholders.length + items.length);
  }

  updatePlaceholderStatus(unique: string, status?: string) {
    this._items.updateOne(unique, { status } as Partial<UmbMediaCollectionItemModel>);
    this.#placeholders.updateOne(unique, { status } as Partial<UmbMediaCollectionItemModel>);
  }

  updatePlaceholderProgress(unique: string, progress: number) {
    this._items.updateOne(unique, { progress } as Partial<UmbMediaCollectionItemModel>);
    this.#placeholders.updateOne(unique, { progress } as Partial<UmbMediaCollectionItemModel>);
  }

  override async requestCollection() {
    new UmbDeprecation({
      removeInVersion: "19.0.0",
      deprecated: "requestCollection",
      solution: "Use .loadCollection method instead",
    }).warn();
    return this._requestCollection();
  }

  protected override async _requestCollection() {
    await this._init;
    if (!this._configured) {
      this._configure();
    }

    // Closed while it was starting, e.g. when a user without root access is taken to their own folder.
    if (!this._repository && !this.getHostElement()?.isConnected) {
      return;
    }

    if (!this._repository) {
      throw new Error(`Missing repository for ${this._manifest}`);
    }

    this._loading.setValue(true);
    const filter = this._filter.getValue();
    const { data } = await this._repository.requestCollection(filter);

    if (data) {
      this.#cleanupPlaceholdersFromCollection(data.items);
      const placeholders = this.#placeholders.getValue();
      this._items.setValue([...placeholders, ...data.items]);
      this._totalItems.setValue(placeholders.length + data.total);
      this.pagination.setTotalItems(placeholders.length + data.total);
    }

    this._loading.setValue(false);
  }

  #cleanupPlaceholdersFromCollection(collection: UmbMediaCollectionItemModel[]) {
    const placeholderItems = this.#placeholders.getValue();
    const dataSet = new Set(collection.map((item) => item.unique));
    const completedPlaceholders = placeholderItems.filter((item) => dataSet.has(item.unique));
    completedPlaceholders.forEach((placeholder) => {
      this.#placeholders.removeOne(placeholder.unique);
    });
  }

  override async requestItemHref(item: UmbMediaCollectionItemModel): Promise<string | undefined> {
    return UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN.generateAbsolute({ unique: item.unique });
  }
}

export { UmbfyMediaOrderMediaCollectionContext as api };
