import { UMB_ACTION_EVENT_CONTEXT } from "@umbraco-cms/backoffice/action";
import { UmbCollectionDefaultElement } from "@umbraco-cms/backoffice/collection";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import { UMB_ENTITY_CONTEXT } from "@umbraco-cms/backoffice/entity";
import { css, customElement, html, ref, state, when } from "@umbraco-cms/backoffice/external/lit";
import { UmbRequestReloadChildrenOfEntityEvent } from "@umbraco-cms/backoffice/entity-action";
import {
  UMB_MEDIA_COLLECTION_CONTEXT,
  UMB_MEDIA_ENTITY_TYPE,
  UMB_MEDIA_ROOT_ENTITY_TYPE,
  UMB_MEDIA_WORKSPACE_CONTEXT,
  UmbMediaTreeRepository,
} from "@umbraco-cms/backoffice/media";
import { observeMultiple } from "@umbraco-cms/backoffice/observable-api";
import { editMediaPath } from "../utils/navigation.js";
import { findFirstAllowedMedia } from "./first-allowed-media.js";
import "./../components/media-order-toolbar.element.js";

@customElement("umbfy-media-order-media-collection")
export class UmbfyMediaOrderMediaCollectionElement extends UmbCollectionDefaultElement {
  @state()
  private _progress = -1;

  @state()
  private _unique: string | null = null;

  #collectionContext?: typeof UMB_MEDIA_COLLECTION_CONTEXT.TYPE;
  #isMediaRoot = false;
  #isRestricted = false;
  #openingFirstAllowed = false;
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

    this.consumeContext(UMB_ENTITY_CONTEXT, (context) => {
      this.observe(context?.entityType, (entityType) => {
        this.#isMediaRoot = entityType === UMB_MEDIA_ROOT_ENTITY_TYPE;
        void this.#openFirstAllowedMedia();
      });
    });

    this.consumeContext(UMB_CURRENT_USER_CONTEXT, (context) => {
      if (!context) {
        return;
      }
      this.observe(
        observeMultiple([context.hasMediaRootAccess, context.mediaStartNodeUniques]),
        ([hasMediaRootAccess, startNodes]) => {
          // Both are undefined until the current user has loaded.
          this.#isRestricted = hasMediaRootAccess === false && !!startNodes?.length;
          void this.#openFirstAllowedMedia();
        },
        "_observeMediaOrderMediaAccess",
      );
    });
  }

  /** A user limited to certain folders gets nothing listed at the Media root, so their first folder is opened instead. */
  async #openFirstAllowedMedia() {
    if (!this.#isMediaRoot || !this.#isRestricted || this.#openingFirstAllowed) {
      return;
    }
    this.#openingFirstAllowed = true;

    const tree = new UmbMediaTreeRepository(this);
    const first = await findFirstAllowedMedia(async (parent) => {
      const { data } = await tree.requestTreeItemsOf({
        parent: { unique: parent, entityType: parent ? UMB_MEDIA_ENTITY_TYPE : UMB_MEDIA_ROOT_ENTITY_TYPE },
        skip: 0,
        take: 100,
      });
      return data?.items ?? [];
    });

    // Replaced, not pushed: Back must leave the Media section instead of returning here.
    if (first && this.isConnected) {
      window.history.replaceState(null, "", editMediaPath(first));
    }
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
