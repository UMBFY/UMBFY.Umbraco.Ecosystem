import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { createAuthConfigLoader } from "../api/auth.js";
import {
  addFavorite,
  fetchPreview,
  removeFavorite,
  type MediaPreviewDto,
} from "../api/media-order-api.js";
import { formatMediaBytes } from "../utils/format-media-bytes.js";

@customElement("umbfy-media-order-preview-modal")
export class UmbfyMediaOrderPreviewModalElement extends UmbLitElement {
  @state() private _preview?: MediaPreviewDto;
  @state() private _loading = true;
  @state() private _error?: string;

  #getAuth = createAuthConfigLoader(this);

  get mediaKey(): string | undefined {
    const data = (this as unknown as { data?: { mediaKey?: string } }).data;
    return data?.mediaKey;
  }

  override connectedCallback() {
    super.connectedCallback();
    void this.#load();
  }

  async #load() {
    const key = this.mediaKey;
    if (!key) {
      this._error = "No media selected.";
      this._loading = false;
      return;
    }

    this._loading = true;
    try {
      this._preview = await fetchPreview(this.#getAuth, key);
      this._error = undefined;
    } catch (error) {
      this._error = error instanceof Error ? error.message : "Failed to load preview";
    } finally {
      this._loading = false;
    }
  }

  async #toggleFavorite() {
    if (!this._preview) {
      return;
    }

    try {
      if (this._preview.isFavorite) {
        await removeFavorite(this.#getAuth, this._preview.mediaKey);
        this._preview = { ...this._preview, isFavorite: false };
      } else {
        await addFavorite(this.#getAuth, this._preview.mediaKey);
        this._preview = { ...this._preview, isFavorite: true };
      }
    } catch {
      // Keep previous state; surface via notification later if needed.
    }
  }

  override render() {
    if (this._loading) {
      return html`<div class="pad"><uui-loader></uui-loader></div>`;
    }

    if (this._error || !this._preview) {
      return html`<div class="pad error">${this._error ?? "Preview unavailable"}</div>`;
    }

    const p = this._preview;
    return html`
      <div class="pad">
        <header>
          <h2>${p.name}</h2>
          <uui-button
            look="secondary"
            label=${p.isFavorite ? "Remove favorite" : "Add favorite"}
            @click=${() => this.#toggleFavorite()}
          >
            ${p.isFavorite ? "★ Favorited" : "☆ Favorite"}
          </uui-button>
        </header>
        <dl>
          <div><dt>Type</dt><dd>${p.mediaTypeAlias}</dd></div>
          <div><dt>MIME</dt><dd>${p.mimeType ?? "—"}</dd></div>
          <div><dt>Extension</dt><dd>${p.extension ?? "—"}</dd></div>
          <div><dt>Size</dt><dd>${formatMediaBytes(p.fileSizeBytes)}</dd></div>
          <div><dt>Dimensions</dt><dd>${p.width && p.height ? `${p.width}×${p.height}` : "—"}</dd></div>
          <div><dt>Created</dt><dd>${p.createDateUtc ?? "—"}</dd></div>
          <div><dt>Modified</dt><dd>${p.updateDateUtc ?? "—"}</dd></div>
          <div><dt>Index</dt><dd>${p.indexStatus ?? "—"}</dd></div>
        </dl>
      </div>
    `;
  }

  static override styles = css`
    .pad {
      padding: var(--uui-size-layout-1);
      min-width: 24rem;
    }

    header {
      display: flex;
      justify-content: space-between;
      gap: var(--uui-size-space-3);
      align-items: center;
    }

    dl {
      display: grid;
      gap: var(--uui-size-space-2);
      margin: var(--uui-size-space-4) 0 0;
    }

    dl > div {
      display: grid;
      grid-template-columns: 8rem 1fr;
      gap: var(--uui-size-space-2);
    }

    dt {
      opacity: 0.7;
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
