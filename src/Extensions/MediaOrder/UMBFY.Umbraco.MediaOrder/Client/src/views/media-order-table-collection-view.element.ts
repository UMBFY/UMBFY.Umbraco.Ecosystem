import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UMB_MEDIA_COLLECTION_CONTEXT } from "@umbraco-cms/backoffice/media";
import { UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN } from "@umbraco-cms/backoffice/media";
import { createAuthConfigLoader } from "../api/auth.js";
import { fetchMediaTypeLabels } from "../api/media-order-api.js";
import { formatMediaBytes } from "../utils/format-media-bytes.js";
import { loadMediaTypeLabels, MediaTypeLabels } from "../utils/media-type-labels.js";

type UserDefinedColumn = {
  alias: string;
  header: string;
  elementName?: string;
  nameTemplate?: string;
};

type MediaTableItem = {
  unique?: string;
  entityType?: string;
  icon?: string;
  name?: string;
  contentTypeAlias?: string;
  createDate?: unknown;
  creator?: string;
  sortOrder?: number;
  updateDate?: unknown;
  updater?: string;
  values?: Array<{ alias?: string; value?: unknown }>;
};

type TableColumn = {
  name: string;
  alias: string;
  elementName?: string;
  labelTemplate?: string;
  allowSorting?: boolean;
  align?: string;
};

@customElement("umbfy-media-order-table-collection-view")
export class UmbfyMediaOrderTableCollectionViewElement extends UmbLitElement {
  @state()
  private _userDefinedProperties?: UserDefinedColumn[];

  @state()
  private _items?: MediaTableItem[];

  @state()
  private _tableConfig = {
    allowSelection: true,
  };

  @state()
  private _tableColumns: TableColumn[] = [];

  @state()
  private _tableItems: Array<Record<string, unknown>> = [];

  @state()
  private _selection: string[] = [];

  #collectionContext?: typeof UMB_MEDIA_COLLECTION_CONTEXT.TYPE;
  #labels = new MediaTypeLabels();

  constructor() {
    super();

    const getAuth = createAuthConfigLoader(this);
    void loadMediaTypeLabels(() => fetchMediaTypeLabels(getAuth)).then((labels) => {
      this.#labels = labels;
      this.#createTableItems();
    });

    this.consumeContext(UMB_MEDIA_COLLECTION_CONTEXT, (collectionContext) => {
      this.#collectionContext = collectionContext;
      this.#observeCollectionContext();
      collectionContext?.setupView(this);
    });
  }

  #observeCollectionContext() {
    if (!this.#collectionContext) {
      return;
    }

    this.observe(
      this.#collectionContext.userDefinedProperties,
      (userDefinedProperties) => {
        this._userDefinedProperties = userDefinedProperties as UserDefinedColumn[];
        this.#createTableHeadings();
        this.#createTableItems();
      },
      "_observeMediaOrderUserDefinedProperties",
    );

    this.observe(
      this.#collectionContext.items,
      (items) => {
        this._items = items as unknown as MediaTableItem[];
        this.#createTableItems();
      },
      "_observeMediaOrderItems",
    );

    this.observe(
      this.#collectionContext.selection.selection,
      (selection) => {
        this._selection = selection;
      },
      "_observeMediaOrderSelection",
    );
  }

  #createTableHeadings() {
    const existingColumns = this._userDefinedProperties ?? [];
    const hasSize = existingColumns.some((column) => column.alias === "umbracoBytes");
    const userColumns: UserDefinedColumn[] = hasSize
      ? existingColumns
      : [
          ...existingColumns,
          {
            alias: "umbracoBytes",
            header: "Size",
          },
        ];

    this._tableColumns = [
      {
        name: this.localize.term("general_name"),
        alias: "name",
        allowSorting: true,
      },
      ...userColumns.map((item) => ({
        name: this.localize.string(item.header),
        alias: item.alias,
        elementName: item.elementName,
        labelTemplate: item.nameTemplate,
        allowSorting: true,
      })),
      { name: "", alias: "entityActions", align: "right" },
    ];
  }

  #createTableItems() {
    if (!this._items) {
      this._tableItems = [];
      return;
    }

    if (this._tableColumns.length === 0) {
      this.#createTableHeadings();
    }

    this._tableItems = this._items.map((item) => {
      const unique = String(item.unique ?? "");
      const data =
        this._tableColumns?.map((column) => {
          const alias = String(column.alias ?? "");
          if (alias === "entityActions") {
            return {
              columnAlias: "entityActions",
              value: html`
                <umb-entity-actions-table-column-view
                  .value=${{
                    entityType: item.entityType,
                    unique,
                    name: item.name,
                  }}
                ></umb-entity-actions-table-column-view>
              `,
            };
          }

          if (alias === "name") {
            const editPath = UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN.generateAbsolute({ unique });
            return {
              columnAlias: "name",
              value: html`
                <uui-button
                  compact
                  href=${editPath}
                  label=${item.name ?? ""}
                  @click=${(event: Event) => this.#onNameClick(event, editPath)}
                ></uui-button>
              `,
            };
          }

          return {
            columnAlias: alias,
            value: column.elementName
              ? {
                  item,
                  editPath: UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN.generateAbsolute({ unique }),
                }
              : this.#getPropertyValueByAlias(item, alias),
          };
        }) ?? [];

      return {
        id: unique,
        icon: item.icon,
        entityType: "media",
        data,
      };
    });
  }

  #onNameClick(event: Event, editPath: string) {
    event.preventDefault();
    event.stopPropagation();
    window.history.pushState(null, "", editPath);
  }

  #getPropertyValueByAlias(item: MediaTableItem, alias: string): unknown {
    switch (alias) {
      case "contentTypeAlias":
        return this.#labels.label(item.contentTypeAlias);
      case "createDate":
        return item.createDate instanceof Date
          ? item.createDate.toLocaleString(this.localize.lang())
          : item.createDate;
      case "name":
        return item.name;
      case "creator":
      case "owner":
        return item.creator;
      case "sortOrder":
        return item.sortOrder;
      case "updateDate":
        return item.updateDate instanceof Date
          ? item.updateDate.toLocaleString(this.localize.lang())
          : item.updateDate;
      case "updater":
        return item.updater;
      case "umbracoBytes":
        return formatMediaBytes(this.#getValue(item, alias));
      default:
        return this.#getValue(item, alias) ?? "";
    }
  }

  #getValue(item: MediaTableItem, alias: string): unknown {
    const values = Array.isArray(item.values) ? item.values : [];
    return values.find((value) => value && (value as { alias?: string }).alias === alias)?.value;
  }

  #handleSelect(event: Event) {
    event.stopPropagation();
    const table = event.target as unknown as { selection: string[] };
    this.#collectionContext?.selection.setSelection(table.selection);
  }

  #handleDeselect(event: Event) {
    event.stopPropagation();
    const table = event.target as unknown as { selection: string[] };
    this.#collectionContext?.selection.setSelection(table.selection);
  }

  #handleOrdering(event: Event) {
    const table = event.target as unknown as { orderingColumn: string; orderingDesc: boolean };
    this.#collectionContext?.setFilter({
      orderBy: table.orderingColumn,
      orderDirection: table.orderingDesc ? "desc" : "asc",
      skip: 0,
    });
  }

  override render() {
    return html`
      <umb-table
        .config=${this._tableConfig}
        .columns=${this._tableColumns}
        .items=${this._tableItems}
        .selection=${this._selection}
        @selected=${this.#handleSelect}
        @deselected=${this.#handleDeselect}
        @ordered=${this.#handleOrdering}
      ></umb-table>
    `;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: block;
        box-sizing: border-box;
        height: auto;
        width: 100%;
      }
    `,
  ];
}

export default UmbfyMediaOrderTableCollectionViewElement;
export { UmbfyMediaOrderTableCollectionViewElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-table-collection-view": UmbfyMediaOrderTableCollectionViewElement;
  }
}
