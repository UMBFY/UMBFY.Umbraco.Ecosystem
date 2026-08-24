import { UmbCollectionViewElementBase } from "@umbraco-cms/backoffice/collection";
import { css, customElement, html, nothing, repeat } from "@umbraco-cms/backoffice/external/lit";
import { UMB_MEDIA_COLLECTION_CONTEXT, UMB_MEDIA_PLACEHOLDER_ENTITY_TYPE } from "@umbraco-cms/backoffice/media";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { formatMediaBytes } from "../utils/format-media-bytes.js";

type MediaGridItem = {
  unique: string;
  status?: unknown;
  entityType: string;
  name?: string;
  icon?: string;
  values?: Array<{ alias?: string; value?: unknown }>;
};

@customElement("umbfy-media-order-grid-collection-view")
export class UmbfyMediaOrderGridCollectionViewElement extends UmbCollectionViewElementBase {
  constructor() {
    super();
    this.consumeContext(UMB_MEDIA_COLLECTION_CONTEXT, (collectionContext) => {
      collectionContext?.setupView(this);
    });
  }

  override render() {
    if (this._loading) {
      return nothing;
    }

    return html`
      <div id="media-grid">
        ${repeat(
          this._items as unknown as MediaGridItem[],
          (item) => item.unique + String(item.status ?? ""),
          (item) => this.#renderItem(item),
        )}
      </div>
    `;
  }

  #renderItem(item: MediaGridItem) {
    const href = item.unique ? this._itemHrefs.get(item.unique) : undefined;
    const size = this.#resolveSize(item);

    return html`
      <div class="item">
        <umb-entity-collection-item-card
          .item=${item}
          href=${href ?? nothing}
          ?selectable=${this._isSelectableItem(item)}
          ?select-only=${this._selectOnly}
          ?selected=${this._isSelectedItem(item.unique)}
          @selected=${() => this._selectItem(item.unique)}
          @deselected=${() => this._deselectItem(item.unique)}
        >
          <umb-entity-actions-bundle
            slot="actions"
            .entityType=${item.entityType}
            .unique=${item.unique}
          ></umb-entity-actions-bundle>
        </umb-entity-collection-item-card>
        ${size
          ? html`<span class="size-badge" title=${`File size ${size}`}>${size}</span>`
          : nothing}
      </div>
    `;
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

      umb-entity-collection-item-card {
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
