import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { createAuthConfigLoader } from "../api/auth.js";
import {
  addFavorite,
  describeError,
  fetchMediaTypeLabels,
  fetchPreview,
  removeFavorite,
  type MediaPreviewDto,
} from "../api/media-order-api.js";
import { formatMediaBytes } from "../utils/format-media-bytes.js";
import { loadMediaTypeLabels, MediaTypeLabels } from "../utils/media-type-labels.js";
import { editMediaPath, navigateTo } from "../utils/navigation.js";
import type { PreviewModalData, PreviewModalValue } from "./tokens.js";

function formatDate(value?: string | null): string {
  if (!value) return "—";
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? "—" : date.toLocaleString();
}

const INDEX_STATUS_LABELS: Record<string, string> = {
  Indexed: "Up to date",
  HashPending: "Waiting to be fingerprinted",
  Failed: "Could not be read",
};

/** Quick look at a media item: large preview, file facts, favorite, open in the media workspace. */
@customElement("umbfy-media-order-preview-modal")
export class UmbfyMediaOrderPreviewModalElement extends UmbModalBaseElement<PreviewModalData, PreviewModalValue> {
  @state() private _preview?: MediaPreviewDto;
  @state() private _loading = true;
  @state() private _error?: string;
  @state() private _labels = new MediaTypeLabels();

  #getAuth = createAuthConfigLoader(this);
  #favoriteChanged = false;

  override connectedCallback() {
    super.connectedCallback();
    void loadMediaTypeLabels(() => fetchMediaTypeLabels(this.#getAuth)).then((labels) => (this._labels = labels));
    void this.#load();
  }

  async #load() {
    const key = this.data?.mediaKey;
    if (!key) {
      this._error = "No media selected.";
      this._loading = false;
      return;
    }
    this._loading = true;
    try {
      this._preview = await fetchPreview(this.#getAuth, key);
    } catch (error) {
      this._error = describeError(error, "The preview could not be loaded.");
    } finally {
      this._loading = false;
    }
  }

  async #toggleFavorite() {
    const preview = this._preview;
    if (!preview) return;
    try {
      if (preview.isFavorite) await removeFavorite(this.#getAuth, preview.mediaKey);
      else await addFavorite(this.#getAuth, preview.mediaKey);
      this._preview = { ...preview, isFavorite: !preview.isFavorite };
      this.#favoriteChanged = true;
    } catch (error) {
      this._error = describeError(error, "The favorite could not be updated.");
    }
  }

  #close() {
    this.value = { favoriteChanged: this.#favoriteChanged };
    this._submitModal();
  }

  #open() {
    if (!this._preview) return;
    this.#close();
    navigateTo(editMediaPath(this._preview.mediaKey));
  }

  override render() {
    const p = this._preview;
    return html`
      <umb-body-layout headline=${p?.name ?? "Preview"}>
        ${this._loading
          ? html`<div class="state"><uui-loader></uui-loader></div>`
          : !p
            ? html`<div class="state error" role="alert">${this._error ?? "Preview unavailable"}</div>`
            : html`
                <div class="body">
                  <div class="image">
                    <umb-imaging-thumbnail
                      .unique=${p.mediaKey}
                      .width=${800}
                      .height=${600}
                      mode="Max"
                      .icon=${this._labels.icon(p.mediaTypeAlias)}
                      .alt=${p.name}
                    ></umb-imaging-thumbnail>
                  </div>
                  ${this._error ? html`<div class="error" role="alert">${this._error}</div>` : nothing}
                  <dl>
                    <div><dt>Type</dt><dd>${this._labels.label(p.mediaTypeAlias)}</dd></div>
                    <div><dt>File</dt><dd>${p.extension ? `.${p.extension}` : "—"} ${p.mimeType ? html`<span class="muted">(${p.mimeType})</span>` : nothing}</dd></div>
                    <div><dt>Size</dt><dd>${formatMediaBytes(p.fileSizeBytes)}</dd></div>
                    <div><dt>Dimensions</dt><dd>${p.width && p.height ? `${p.width} × ${p.height} px` : "—"}</dd></div>
                    <div><dt>Uploaded</dt><dd>${formatDate(p.createDateUtc)}</dd></div>
                    <div><dt>Modified</dt><dd>${formatDate(p.updateDateUtc)}</dd></div>
                    <div><dt>Index</dt><dd>${INDEX_STATUS_LABELS[p.indexStatus ?? ""] ?? p.indexStatus ?? "—"}</dd></div>
                  </dl>
                </div>
              `}
        ${p
          ? html`<uui-button slot="actions" look="secondary" label=${p.isFavorite ? "Remove from favorites" : "Add to favorites"}
                @click=${() => this.#toggleFavorite()}>
                <uui-icon name=${p.isFavorite ? "icon-star" : "icon-favorite"}></uui-icon>
                ${p.isFavorite ? "Favorited" : "Favorite"}
              </uui-button>
              <uui-button slot="actions" look="secondary" label="Open media" @click=${() => this.#open()}>Open</uui-button>`
          : nothing}
        <uui-button slot="actions" look="primary" label="Close" @click=${() => this.#close()}>Close</uui-button>
      </umb-body-layout>
    `;
  }

  static override styles = css`
    .body {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-5);
    }
    .image {
      display: flex;
      justify-content: center;
      background: var(--uui-color-surface-alt);
      border-radius: var(--uui-border-radius);
      min-height: 12rem;
    }
    .image umb-imaging-thumbnail {
      width: 100%;
      max-height: 60vh;
    }
    dl {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr));
      gap: var(--uui-size-space-3);
      margin: 0;
    }
    dt {
      font-size: var(--uui-type-small-size);
      color: var(--uui-color-text-alt);
    }
    dd {
      margin: 0;
      font-weight: 600;
    }
    .muted {
      color: var(--uui-color-text-alt);
      font-weight: 400;
    }
    .state {
      padding: var(--uui-size-layout-1);
    }
    .error {
      color: var(--uui-color-danger);
    }
  `;
}

export default UmbfyMediaOrderPreviewModalElement;
export { UmbfyMediaOrderPreviewModalElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-preview-modal": UmbfyMediaOrderPreviewModalElement;
  }
}
