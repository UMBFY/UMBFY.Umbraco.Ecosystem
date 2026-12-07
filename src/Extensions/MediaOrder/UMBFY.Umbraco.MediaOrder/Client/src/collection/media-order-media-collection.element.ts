import { UMB_ACTION_EVENT_CONTEXT } from "@umbraco-cms/backoffice/action";
import { UmbCollectionDefaultElement } from "@umbraco-cms/backoffice/collection";
import { css, customElement, html, ref, state, when } from "@umbraco-cms/backoffice/external/lit";
import { UmbRequestReloadChildrenOfEntityEvent } from "@umbraco-cms/backoffice/entity-action";
import {
  UMB_MEDIA_COLLECTION_CONTEXT,
  UMB_MEDIA_ENTITY_TYPE,
  UMB_MEDIA_ROOT_ENTITY_TYPE,
  UMB_MEDIA_WORKSPACE_CONTEXT,
} from "@umbraco-cms/backoffice/media";
import "./../components/media-order-toolbar.element.js";

@customElement("umbfy-media-order-media-collection")
export class UmbfyMediaOrderMediaCollectionElement extends UmbCollectionDefaultElement {
  @state()
  private _progress = -1;

  @state()
  private _unique: string | null = null;

  #collectionContext?: typeof UMB_MEDIA_COLLECTION_CONTEXT.TYPE;
  #toolbar?: HTMLElement & { triggerUploadRefresh?: () => void };

  constructor() {
    super();

    this.consumeContext(UMB_MEDIA_COLLECTION_CONTEXT, (context) => {
      this.#collectionContext = context;
    });

    this.consumeContext(UMB_MEDIA_WORKSPACE_CONTEXT, (instance) => {
      this.observe(instance?.unique, (unique) => {
        this._unique = unique ?? null;
      });
    });
  }

  #observeProgressItems = (element?: Element) => {
    const dropzone = element as
      | {
          progressItems(): unknown;
        }
      | undefined;

    if (!dropzone) {
      return;
    }

    this.observe(
      dropzone.progressItems() as never,
      (progressItems: Array<{
        unique: string;
        status?: string;
        progress: number;
        folder?: { name?: string };
      }>) => {
        progressItems.forEach((item) => {
          if (item.folder?.name) {
            return;
          }

          this.#collectionContext?.updatePlaceholderStatus(item.unique, item.status as never);
          this.#collectionContext?.updatePlaceholderProgress(item.unique, item.progress);
        });
      },
      "_observeMediaOrderProgressItems",
    );
  };

  #captureToolbar(element: Element | undefined) {
    this.#toolbar = (element as HTMLElement & { triggerUploadRefresh?: () => void }) ?? undefined;
  }

  #setupPlaceholders(event: Event) {
    event.preventDefault();
    const submitted = event as Event & {
      items: Array<{
        parentUnique?: string | null;
        unique: string;
        status: string;
        temporaryFile?: { file: File };
        folder?: { name?: string };
      }>;
    };

    const placeholders = submitted.items
      .filter((item: { parentUnique?: string | null }) => item.parentUnique === this._unique)
      .map((item: {
        unique: string;
        status: string;
        temporaryFile?: { file: File };
        folder?: { name?: string };
      }) => ({
        unique: item.unique,
        status: item.status,
        name: item.temporaryFile?.file.name ?? item.folder?.name,
      }));

    this.#collectionContext?.setPlaceholders(placeholders as never);
  }

  async #onComplete(event: Event) {
    event.preventDefault();
    this._progress = -1;
    this.#toolbar?.triggerUploadRefresh?.();

    const eventContext = await this.getContext(UMB_ACTION_EVENT_CONTEXT);
    if (!eventContext) {
      throw new Error("Could not get event context");
    }

    eventContext.dispatchEvent(
      new UmbRequestReloadChildrenOfEntityEvent({
        entityType: this._unique ? UMB_MEDIA_ENTITY_TYPE : UMB_MEDIA_ROOT_ENTITY_TYPE,
        unique: this._unique,
      }),
    );
  }

  #onProgress(event: Event & { loaded: number; total: number }) {
    event.preventDefault();
    this._progress = (event.loaded / event.total) * 100;
    if (this._progress >= 100) {
      this._progress = -1;
    }
  }

  protected override renderToolbar() {
    return html`
      <umb-collection-toolbar slot="header">
        <umbfy-media-order-toolbar
          .folderKey=${this._unique}
          ${ref((element) => this.#captureToolbar(element))}
        ></umbfy-media-order-toolbar>
      </umb-collection-toolbar>
      ${when(
        this._progress >= 0,
        () => html`<uui-loader-bar progress=${this._progress}></uui-loader-bar>`,
      )}
      <umb-dropzone-media
        id="dropzone"
        ${ref(this.#observeProgressItems)}
        multiple
        .parentUnique=${this._unique}
        @submitted=${this.#setupPlaceholders}
        @complete=${this.#onComplete}
        @progress=${this.#onProgress}
      ></umb-dropzone-media>
    `;
  }

  static override styles = [
    css`
      umb-collection-toolbar {
        min-width: 0;
        width: 100%;
      }

      umbfy-media-order-toolbar {
        display: flex;
        min-width: 0;
        width: 100%;
        flex: 1 1 auto;
      }
    `,
  ];
}

export default UmbfyMediaOrderMediaCollectionElement;
export { UmbfyMediaOrderMediaCollectionElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-media-collection": UmbfyMediaOrderMediaCollectionElement;
  }
}
