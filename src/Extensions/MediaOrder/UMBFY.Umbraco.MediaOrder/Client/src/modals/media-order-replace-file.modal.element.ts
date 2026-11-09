import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { createAuthConfigLoader } from "../api/auth.js";
import { describeError, replaceMediaFile } from "../api/media-order-api.js";
import { formatMediaBytes } from "../utils/format-media-bytes.js";
import type { ReplaceFileModalData, ReplaceFileModalValue } from "./tokens.js";

/**
 * Replace the file behind a media item while keeping the item itself (its key, name, references and history).
 * The new file must fit the item's media type and the site's upload rules.
 */
@customElement("umbfy-media-order-replace-file-modal")
export class UmbfyMediaOrderReplaceFileModalElement extends UmbModalBaseElement<ReplaceFileModalData, ReplaceFileModalValue> {
  @state() private _file?: File;
  @state() private _busy = false;
  @state() private _error?: string;
  @state() private _done = false;

  #getAuth = createAuthConfigLoader(this);

  async #replace() {
    if (!this._file || !this.data?.mediaKey) return;
    this._busy = true;
    this._error = undefined;
    try {
      await replaceMediaFile(this.#getAuth, this.data.mediaKey, this._file);
      this._done = true;
    } catch (error) {
      this._error =
        (error as { userMessage?: string }).userMessage ??
        ((error as { status?: number }).status === 404
          ? "This media item no longer exists or you don't have access to it."
          : describeError(error, "The file could not be replaced."));
    } finally {
      this._busy = false;
    }
  }

  #close() {
    this.value = { replaced: this._done };
    if (this._done) this._submitModal();
    else this._rejectModal();
  }

  override render() {
    return html`
      <uui-dialog-layout headline=${`Replace file of “${this.data?.name ?? "media"}”`}>
        <div class="body">
          ${this._done
            ? html`<div class="callout positive" role="status">
                <strong>File replaced.</strong>
                <span>Pages using this media now show the new file. Browsers and CDNs may show the old copy until their cache expires.</span>
              </div>`
            : html`
                <p>
                  The media item stays the same: pages and pickers that use it keep working. Only the file changes. Choose a
                  file of the same kind (for example an image for an image).
                </p>
                <label class="pick">
                  <input type="file" @change=${(e: Event) => {
                    this._file = (e.target as HTMLInputElement).files?.[0];
                    this._error = undefined;
                  }} />
                  <span class="button">Choose file</span>
                  ${this._file ? html`<span>${this._file.name} · ${formatMediaBytes(this._file.size)}</span>` : html`<span class="muted">No file chosen</span>`}
                </label>
              `}
          ${this._error ? html`<div class="callout danger" role="alert">${this._error}</div>` : nothing}
        </div>
        <uui-button slot="actions" label="Close" @click=${() => this.#close()}>${this._done ? "Done" : "Cancel"}</uui-button>
        ${this._done
          ? nothing
          : html`<uui-button slot="actions" look="primary" color="danger" label="Replace file"
              ?disabled=${!this._file || this._busy} @click=${() => this.#replace()}>
              ${this._busy ? "Replacing…" : "Replace file"}
            </uui-button>`}
      </uui-dialog-layout>
    `;
  }

  static override styles = css`
    .body {
      display: flex;
      flex-direction: column;
      gap: var(--uui-size-space-4);
      max-width: 34rem;
    }
    p {
      margin: 0;
    }
    .pick {
      display: flex;
      align-items: center;
      gap: var(--uui-size-space-3);
      flex-wrap: wrap;
      cursor: pointer;
    }
    .pick input {
      position: absolute;
      width: 1px;
      height: 1px;
      opacity: 0;
    }
    .pick:focus-within .button {
      outline: 2px solid var(--uui-color-focus);
    }
    .button {
      padding: var(--uui-size-space-2) var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border-emphasis);
      border-radius: var(--uui-border-radius);
      font-weight: 700;
    }
    .muted {
      color: var(--uui-color-text-alt);
    }
    .callout {
      display: flex;
      flex-direction: column;
      gap: 2px;
      padding: var(--uui-size-space-3) var(--uui-size-space-4);
      border: 1px solid var(--uui-color-border);
      border-left-width: 4px;
      border-radius: var(--uui-border-radius);
    }
    .callout.positive {
      border-left-color: var(--uui-color-positive);
    }
    .callout.danger {
      border-left-color: var(--uui-color-danger);
    }
  `;
}

export default UmbfyMediaOrderReplaceFileModalElement;
export { UmbfyMediaOrderReplaceFileModalElement as element };

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-media-order-replace-file-modal": UmbfyMediaOrderReplaceFileModalElement;
  }
}
