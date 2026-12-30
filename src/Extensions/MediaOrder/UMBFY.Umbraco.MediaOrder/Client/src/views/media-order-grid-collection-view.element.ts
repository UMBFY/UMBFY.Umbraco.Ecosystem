import { UmbFileDropzoneItemStatus } from "@umbraco-cms/backoffice/dropzone";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { css, customElement, html, nothing, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import {
  UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN,
  UMB_MEDIA_COLLECTION_CONTEXT,
  UMB_MEDIA_PLACEHOLDER_ENTITY_TYPE,
} from "@umbraco-cms/backoffice/media";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { formatMediaBytes } from "../utils/format-media-bytes.js";
import { hasMediaCollectionCard, type CollectionCardManifest } from "../utils/media-collection-card.js";

type MediaGridItem = {
  unique: string;
  status?: unknown;
  progress?: number;
  entityType: string;
  name?: string;
  icon?: string;
  values?: Array<{ alias?: string; value?: unknown }>;
};

// Umbraco's own collection view base class is only exported from 17.2; importing it leaves the Media section blank on 17.0
// and 17.1, so this extends UmbLitElement.
@customElement("umbfy-media-order-grid-collection-view")
export class UmbfyMediaOrderGridCollectionViewElement extends UmbLitElement {
  @state()
  private _items: MediaGridItem[] = [];

  @state()
  private _selection: string[] = [];

  @state()
  private _hasNativeCard = false;

  #collectionContext?: typeof UMB_MEDIA_COLLECTION_CONTEXT.TYPE;

  constructor() {
    super();

    this.observe(
      umbExtensionsRegistry.byType("entityCollectionItemCard" as never),
      (cards) => {
        this._hasNativeCard = hasMediaCollectionCard(cards as unknown as CollectionCardManifest[]);
      },
      "_observeMediaOrderNativeCard",
    );

    this.consumeContext(UMB_MEDIA_COLLECTION_CONTEXT, (collectionContext) => {
      this.#collectionContext = collectionContext;
      collectionContext?.setupView(this);
      this.observe(
        collectionContext?.items,
        (items) => {
          this._items = (items ?? []) as unknown as MediaGridItem[];
        },
        "_observeMediaOrderItems",
      );
      this.observe(
        collectionContext?.selection.selection,
        (selection) => {
          this._selection = (selection ?? []).filter((unique): unique is string => !!unique);
        },
        "_observeMediaOrderSelection",
      );
    });
  }

  override render() {
    return html`
      <div id="media-grid">
        ${repeat(
          this._items,
          (item) => item.unique + String(item.status ?? ""),
          (item) => this.#renderItem(item),
        )}
      </div>
    `;
  }

  #renderItem(item: MediaGridItem) {
    const size = this.#resolveSize(item);

    return html`
      <div class="item">
        ${this._hasNativeCard ? this.#renderNativeCard(item) : this.#renderCard(item)}
        ${size
          ? html`<span class="size-badge" title=${`File size ${size}`}>${size}</span>`
          : nothing}
      </div>
    `;
  }

  #renderNativeCard(item: MediaGridItem) {
    return html`
      <umb-entity-collection-item-card
        .item=${item}
        href=${this.#getEditUrl(item)}
        ?selectable=${this.#isSelectable(item)}
        ?select-only=${this._selection.length > 0}
        ?selected=${this._selection.includes(item.unique)}
        @selected=${() => this.#collectionContext?.selection.select(item.unique)}
        @deselected=${() => this.#collectionContext?.selection.deselect(item.unique)}
      >
        ${this.#renderActions(item)}
      </umb-entity-collection-item-card>
    `;
  }

  /** Umbraco versions without a media card of their own: the card their native media grid uses. */
  #renderCard(item: MediaGridItem) {
    if (item.entityType === UMB_MEDIA_PLACEHOLDER_ENTITY_TYPE) {
      return html`
        <uui-card-media disabled name=${item.name ?? ""}>
          <umb-temporary-file-badge
            .progress=${item.progress ?? 0}
            ?complete=${item.status === UmbFileDropzoneItemStatus.COMPLETE}
            ?error=${item.status !== UmbFileDropzoneItemStatus.WAITING &&
            item.status !== UmbFileDropzoneItemStatus.COMPLETE}
          ></umb-temporary-file-badge>
        </uui-card-media>
      `;
    }

    return html`
      <uui-card-media
        name=${item.name ?? ""}
        data-mark=${`${item.entityType}:${item.unique}`}
        href=${this.#getEditUrl(item)}
        ?selectable=${this.#isSelectable(item)}
        ?select-only=${this._selection.length > 0}
        ?selected=${this._selection.includes(item.unique)}
        @selected=${() => this.#collectionContext?.selection.select(item.unique)}
        @deselected=${() => this.#collectionContext?.selection.deselect(item.unique)}
      >
        <umb-imaging-thumbnail
          .unique=${item.unique}
          alt=${item.name ?? ""}
          icon=${item.icon ?? "icon-picture"}
        ></umb-imaging-thumbnail>
        ${this.#renderActions(item)}
      </uui-card-media>
    `;
  }

  #renderActions(item: MediaGridItem) {
    return html`<umb-entity-actions-bundle
      slot="actions"
      .entityType=${item.entityType}
      .unique=${item.unique}
    ></umb-entity-actions-bundle>`;
  }

  #getEditUrl(item: MediaGridItem) {
    return UMB_EDIT_MEDIA_WORKSPACE_PATH_PATTERN.generateAbsolute({ unique: item.unique });
  }

  #isSelectable(item: MediaGridItem) {
    const selection = this.#collectionContext?.selection;
    return !!selection?.getSelectable() && (selection.selectableFilter?.(item as never) ?? true);
  }

  #resolveSize(item: MediaGridItem): string {
    if (item.entityType === UMB_MEDIA_PLACEHOLDER_ENTITY_TYPE) {
      return "";
    }

    const rawValue = item.values?.find((value) => value.alias === "umbracoBytes")?.value;
    const formatted = formatMediaBytes(rawValue);
    return formatted === "—" ? "" : formatted;
  }

  static override styles = [
    UmbTextStyles,
    css`
      :host {
        display: flex;
        flex-direction: column;
      }

      #media-grid {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(200px, 1fr));
        grid-auto-rows: 200px;
        gap: var(--uui-size-space-5);
      }

      .item {
        position: relative;
        min-height: 0;
        height: 100%;
      }

      umb-entity-collection-item-card,
      uui-card-media {
        display: block;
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
        letter-spacing: 0.01em;
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
        pointer-events: none;
        box-shadow: 0 1px 2px rgba(0, 0, 0, 0.25);
      }
    `,
  ];
}

export default UmbfyMediaOrderGridCollectionViewElement;
export { UmbfyMediaOrderGridCollectionViewElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-grid-collection-view": UmbfyMediaOrderGridCollectionViewElement;
  }
}
